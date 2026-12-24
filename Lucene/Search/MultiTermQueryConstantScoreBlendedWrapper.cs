using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// This class provides the functionality behind <see cref="MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE"/>. It maintains a boolean query-like approach over a
/// limited number of the most costly terms while rewriting the remaining terms into a filter bitset.
/// </summary>
internal sealed class MultiTermQueryConstantScoreBlendedWrapper<Q> : AbstractMultiTermQueryConstantScoreWrapper<Q>
    where Q : MultiTermQuery
{
    // postings lists under this threshold will always be "pre-processed" into a bitset
    private static readonly int POSTINGS_PRE_PROCESS_THRESHOLD = 512;
    internal MultiTermQueryConstantScoreBlendedWrapper(Q query) : base(query)
    {
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousRewritingWeight(query, boost, scoreMode, searcher, this);
    }

    private sealed class AnonymousRewritingWeight : RewritingWeight
    {
        protected override WeightOrDocIdSetIterator RewriteInner(LeafReaderContext context, int fieldDocCount, Terms terms, TermsEnum termsEnum, IList<TermAndState> collectedTerms, long leadCost)
        {
            DocIdSetBuilder otherTerms = new DocIdSetBuilder(context.Reader().MaxDoc(), terms);
            PriorityQueue<PostingsEnum> highFrequencyTerms = PriorityQueue<PostingsEnum>.UsingComparator(collectedTerms.Count, Comparator.ComparingLong<PostingsEnum>(v => v.Cost()));
            // Handle the already-collected terms:
            PostingsEnum reuse = null;
            if (collectedTerms.IsEmpty() == false)
            {
                TermsEnum termsEnum2 = terms.GetEnumerator();
                foreach (TermAndState t in collectedTerms)
                {
                    termsEnum2.SeekExact(t.term, t.state);
                    reuse = termsEnum2.Postings(reuse, PostingsEnum.NONE);
                    if (t.docFreq <= POSTINGS_PRE_PROCESS_THRESHOLD)
                    {
                        otherTerms.Add(reuse);
                    }
                    else
                    {
                        highFrequencyTerms.Add(reuse);
                        // can't reuse since we haven't processed the postings
                        reuse = null;
                    }
                }
            }

            // Then collect remaining terms:
            do
            {
                reuse = termsEnum.Postings(reuse, PostingsEnum.NONE);
                // If a term contains all docs with a value for the specified field, we can discard the
                // other terms and just use the dense term's postings:
                int docFreq = termsEnum.DocFreq();
                if (fieldDocCount == docFreq)
                {
                    TermStates termStates = new TermStates(searcher.GetTopReaderContext());
                    termStates.Register(termsEnum.TermState(), context.ord, docFreq, termsEnum.TotalTermFreq());
                    Query q = new ConstantScoreQuery(new TermQuery(new Term(this.pclass.query.field, termsEnum.Term()), termStates));
                    Weight weight = searcher.Rewrite(q).CreateWeight(searcher, scoreMode, Score());
                    return new WeightOrDocIdSetIterator(weight);
                }

                if (docFreq <= POSTINGS_PRE_PROCESS_THRESHOLD)
                {
                    otherTerms.Add(reuse);
                }
                else
                {
                    PostingsEnum dropped = highFrequencyTerms.InsertWithOverflow(reuse);
                    if (dropped != null)
                    {
                        otherTerms.Add(dropped);
                    }

                    // Reuse the postings that drop out of the PQ. Note that `dropped` will be null here
                    // if nothing is evicted, meaning we will _not_ reuse any postings (which is intentional
                    // since we can't reuse postings that are in the PQ).
                    reuse = dropped;
                }
            }
            while (termsEnum.Next() != null);
            IList<DisiWrapper> subs = new List<DisiWrapper>(highFrequencyTerms.Size() + 1);
            foreach (DocIdSetIterator disi in highFrequencyTerms)
            {
                Scorer ds = WrapWithDummyScorer(this, disi);
                subs.Add(new DisiWrapper(ds, false));
            }

            Scorer s = WrapWithDummyScorer(this, otherTerms.Build().GetEnumerator());
            subs.Add(new DisiWrapper(s, false));
            return new WeightOrDocIdSetIterator(new DisjunctionDISIApproximation(subs, leadCost));
        }

        private readonly ScoreMode scoreMode;
        private readonly IndexSearcher searcher;
        private readonly MultiTermQueryConstantScoreBlendedWrapper<Q> pclass;
        public AnonymousRewritingWeight(MultiTermQuery query, float boost, ScoreMode scoreMode, IndexSearcher searcher, MultiTermQueryConstantScoreBlendedWrapper<Q> pclass) : base(query, boost, scoreMode, searcher)
        {
            this.scoreMode = scoreMode;
            this.searcher = searcher;
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Wraps a DISI with a "dummy" scorer so we can easily use <see cref="DisiWrapper"/> and <see cref="DisjunctionDISIApproximation"/> as-is. This is really just a convenient vehicle to get the DISI
    /// into the priority queue used by <see cref="DisjunctionDISIApproximation"/>. The <see cref="Scorer"/>
    /// ultimately provided by the weight provides a constant boost and reflects the actual score mode.
    /// </summary>
    private static Scorer WrapWithDummyScorer(Weight weight, DocIdSetIterator disi)
    {
        // The score and score mode do not actually matter here, except that using TOP_SCORES results
        // in another wrapper object getting created around the disi, so we try to avoid that:
        return new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, disi);
    }
}
