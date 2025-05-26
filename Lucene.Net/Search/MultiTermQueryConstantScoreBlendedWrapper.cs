using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
internal sealed class MultiTermQueryConstantScoreBlendedWrapper<Q> : AbstractMultiTermQueryConstantScoreWrapper<Q>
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

    private sealed class AnonymousPriorityQueue : PriorityQueue
    {
        protected bool LessThan(PostingsEnum a, PostingsEnum b)
        {
            return a.Cost() < b.Cost();
        }
    }

    private sealed class AnonymousRewritingWeight : RewritingWeight
    {
        protected override WeightOrDocIdSetIterator RewriteInner(LeafReaderContext context, int fieldDocCount, Terms terms, Org.Apache.Lucene.Index.TermsEnum termsEnum, IList<TermAndState> collectedTerms)
        {
            DocIdSetBuilder otherTerms = new DocIdSetBuilder(context.Reader().MaxDoc(), terms);
            PriorityQueue<PostingsEnum> highFrequencyTerms = new AnonymousPriorityQueue(collectedTerms.Count);
            // Handle the already-collected terms:
            PostingsEnum reuse = null;
            if (collectedTerms.IsEmpty() == false)
            {
                Org.Apache.Lucene.Index.TermsEnum termsEnum2 = terms.GetEnumerator();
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
            DisiPriorityQueue subs = new DisiPriorityQueue(highFrequencyTerms.Count() + 1);
            foreach (DocIdSetIterator disi in highFrequencyTerms)
            {
                Scorer s = WrapWithDummyScorer(this, disi);
                subs.Add(new DisiWrapper(s));
            }

            Scorer s = WrapWithDummyScorer(this, otherTerms.Build().GetEnumerator());
            subs.Add(new DisiWrapper(s));
            return new WeightOrDocIdSetIterator(new DisjunctionDISIApproximation(subs));
        }

        private readonly Org.Apache.Lucene.Search.MultiTermQuery query;
        private readonly float boost;
        private readonly Org.Apache.Lucene.Search.ScoreMode scoreMode;
        private readonly Org.Apache.Lucene.Search.IndexSearcher searcher;
        private readonly MultiTermQueryConstantScoreBlendedWrapper pclass;
        public AnonymousRewritingWeight(Org.Apache.Lucene.Search.MultiTermQuery query, float boost, Org.Apache.Lucene.Search.ScoreMode scoreMode, Org.Apache.Lucene.Search.IndexSearcher searcher, MultiTermQueryConstantScoreBlendedWrapper pclass) : base(query, boost, scoreMode, searcher)
        {
            this.query = query;
            this.boost = boost;
            this.scoreMode = scoreMode;
            this.searcher = searcher;
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Wraps a DISI with a "dummy" scorer so we can easily use {@link DisiWrapper} and {@link
    /// DisjunctionDISIApproximation} as-is. This is really just a convenient vehicle to get the DISI
    /// into the priority queue used by {@link DisjunctionDISIApproximation}. The {@link Scorer}
    /// ultimately provided by the weight provides a constant boost and reflects the actual score mode.
    /// </summary>
    private static Scorer WrapWithDummyScorer(Weight weight, DocIdSetIterator disi)
    {
        // The score and score mode do not actually matter here, except that using TOP_SCORES results
        // in another wrapper object getting created around the disi, so we try to avoid that:
        return new ConstantScoreScorer(1F, ScoreMode.COMPLETE_NO_SCORES, disi);
    }
}
