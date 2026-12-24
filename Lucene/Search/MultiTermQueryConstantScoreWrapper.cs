using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// This class provides the functionality behind <see cref="MultiTermQuery.CONSTANT_SCORE_REWRITE"/>. It
/// tries to rewrite per-segment as a boolean query that returns a constant score and otherwise fills
/// a bit set with matches and builds a Scorer on top of this bit set.
/// </summary>
internal sealed class MultiTermQueryConstantScoreWrapper<Q> : AbstractMultiTermQueryConstantScoreWrapper<Q>
    where Q : MultiTermQuery
{
    internal MultiTermQueryConstantScoreWrapper(Q query) : base(query)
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
            DocIdSetBuilder builder = new DocIdSetBuilder(context.Reader().MaxDoc(), terms);
            PostingsEnum docs = null;
            // Handle the already-collected terms:
            if (collectedTerms.IsEmpty() == false)
            {
                TermsEnum termsEnum2 = terms.GetEnumerator();
                foreach (TermAndState t in collectedTerms)
                {
                    termsEnum2.SeekExact(t.term, t.state);
                    docs = termsEnum2.Postings(docs, PostingsEnum.NONE);
                    builder.Add(docs);
                }
            }

            // Then keep filling the bit set with remaining terms:
            do
            {
                docs = termsEnum.Postings(docs, PostingsEnum.NONE);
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

                builder.Add(docs);
            }
            while (termsEnum.Next() != null);
            return new WeightOrDocIdSetIterator(builder.Build().GetEnumerator());
        }

        private readonly ScoreMode scoreMode;
        private readonly IndexSearcher searcher;
        private readonly MultiTermQueryConstantScoreWrapper<Q> pclass;
        public AnonymousRewritingWeight(MultiTermQuery query, float boost, ScoreMode scoreMode, IndexSearcher searcher, MultiTermQueryConstantScoreWrapper<Q> pclass) : base(query, boost, scoreMode, searcher)
        {
            this.scoreMode = scoreMode;
            this.searcher = searcher;
            this.pclass = pclass;
        }
    }
}
