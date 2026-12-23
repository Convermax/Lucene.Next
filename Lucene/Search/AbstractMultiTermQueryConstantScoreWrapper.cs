using Lucene.Index;
using Lucene.Util;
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

namespace Lucene.Search;
internal abstract class AbstractMultiTermQueryConstantScoreWrapper<Q> : Query, Accountable
    where Q: MultiTermQuery
{
    // mtq that matches 16 terms or less will be executed as a regular disjunction
    internal static readonly int BOOLEAN_REWRITE_TERM_COUNT_THRESHOLD = 16;
    protected readonly Q query;
    protected AbstractMultiTermQueryConstantScoreWrapper(Q query)
    {
        this.query = query;
    }

    public virtual long RamBytesUsed()
    {
        if (query is Accountable accountable)
        {
            return RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + RamUsageEstimator.NUM_BYTES_OBJECT_REF + accountable.RamBytesUsed();
        }

        return RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + RamUsageEstimator.NUM_BYTES_OBJECT_REF + RamUsageEstimator.QUERY_DEFAULT_RAM_BYTES_USED;
    }

    public override string ToString(string field)
    {
        // query.toString should be ok for the filter, too, if the query boost is 1.0f
        return query.ToString(field);
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && query.Equals(((AbstractMultiTermQueryConstantScoreWrapper<Q>)(other)).query);
    }

    public override int GetHashCode()
    {
        return 31 * ClassHash() + query.GetHashCode();
    }

    /// <summary>
    /// Returns the encapsulated query
    /// </summary>
    public virtual Q GetQuery()
    {
        return query;
    }

    /// <summary>
    /// Returns the field name for this query
    /// </summary>
    public virtual string GetField()
    {
        return query.GetField();
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(GetField()))
        {
            query.Visit(visitor.GetSubVisitor(BooleanClause.Occur.FILTER, this));
        }
    }

    protected sealed class TermAndState
    {
        internal readonly BytesRef term;
        internal readonly TermState state;
        internal readonly int docFreq;
        internal readonly long totalTermFreq;
        internal TermAndState(BytesRef term, TermState state, int docFreq, long totalTermFreq)
        {
            this.term = term;
            this.state = state;
            this.docFreq = docFreq;
            this.totalTermFreq = totalTermFreq;
        }
    }

    protected sealed class WeightOrDocIdSetIterator
    {
        internal readonly Weight weight;
        internal readonly DocIdSetIterator iterator;
        internal WeightOrDocIdSetIterator(Weight weight)
        {
            this.weight = Objects.RequireNonNull(weight);
            this.iterator = null;
        }

        internal WeightOrDocIdSetIterator(DocIdSetIterator iterator)
        {
            this.iterator = iterator;
            this.weight = null;
        }
    }

    protected abstract class RewritingWeight : ConstantScoreWeight
    {
        private readonly MultiTermQuery q;
        private readonly ScoreMode scoreMode;
        private readonly IndexSearcher searcher;
        protected RewritingWeight(MultiTermQuery q, float boost, ScoreMode scoreMode, IndexSearcher searcher) : base(q, boost)
        {
            this.q = q;
            this.scoreMode = scoreMode;
            this.searcher = searcher;
        }

        /// <summary>
        /// Rewrite the query as either a {@link Weight} or a {@link DocIdSetIterator} wrapped in a
        /// {@link WeightOrDocIdSetIterator}. Before this is called, the weight will attempt to "collect"
        /// found terms up to a threshold. If fewer terms than the threshold are found, the query will
        /// simply be rewritten into a {@link BooleanQuery} and this method will not be called. This will
        /// only be called if it is determined there are more found terms. At the point this method is
        /// invoked, {@code termsEnum} will be positioned on the next "uncollected" term. The terms that
        /// were already collected will be in {@code collectedTerms}.
        /// </summary>
        protected abstract WeightOrDocIdSetIterator RewriteInner(LeafReaderContext context, int fieldDocCount, Terms terms, Lucene.Index.TermsEnum termsEnum, IList<TermAndState> collectedTerms, long leadCost);
        private WeightOrDocIdSetIterator RewriteAsBooleanQuery(LeafReaderContext context, IList<TermAndState> collectedTerms)
        {
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            foreach (TermAndState t in collectedTerms)
            {
                TermStates termStates = new TermStates(searcher.GetTopReaderContext());
                termStates.Register(t.state, context.ord, t.docFreq, t.totalTermFreq);
                bq.Add(new TermQuery(new Term(this.q.field, t.term), termStates), BooleanClause.Occur.SHOULD);
            }

            Query q = new ConstantScoreQuery(bq.Build());
            Weight weight = searcher.Rewrite(q).CreateWeight(searcher, scoreMode, Score());
            return new WeightOrDocIdSetIterator(weight);
        }

        private bool CollectTerms(int fieldDocCount, Lucene.Index.TermsEnum termsEnum, IList<TermAndState> terms)
        {
            int threshold = Math.Min(BOOLEAN_REWRITE_TERM_COUNT_THRESHOLD, IndexSearcher.GetMaxClauseCount());
            for (int i = 0; i < threshold; i++)
            {
                BytesRef term = termsEnum.Next();
                if (term == null)
                {
                    return true;
                }

                TermState state = termsEnum.TermState();
                int docFreq = termsEnum.DocFreq();
                TermAndState termAndState = new TermAndState(BytesRef.DeepCopyOf(term), state, docFreq, termsEnum.TotalTermFreq());
                if (fieldDocCount == docFreq)
                {
                    // If the term contains every document with a value for the field, we can ignore all
                    // other terms:
                    terms.Clear();
                    terms.Add(termAndState);
                    return true;
                }

                terms.Add(termAndState);
            }

            return termsEnum.Next() == null;
        }

        private Scorer ScorerForIterator(DocIdSetIterator iterator)
        {
            if (iterator == null)
            {
                return null;
            }

            return new ConstantScoreScorer(Score(), scoreMode, iterator);
        }

        public override Matches Matches(LeafReaderContext context, int doc)
        {
            Terms terms = context.Reader().Terms(q.field);
            if (terms == null)
            {
                return null;
            }

            return MatchesUtils.ForField(q.field, (() => DisjunctionMatchesIterator.FromTermsEnum(context, doc, q, q.field, q.GetTermsEnum(terms))));
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            Terms terms = context.Reader().Terms(q.GetField());
            if (terms == null)
            {
                return null;
            }

            if (Asserts.Enabled && !(terms != null))
                throw new InvalidOperationException("terms!=null");
            int fieldDocCount = terms.GetDocCount();
            Lucene.Index.TermsEnum termsEnum = q.GetTermsEnum(terms);
            if (Asserts.Enabled && !(termsEnum != null))
                throw new InvalidOperationException("termsEnum!=null");
            long cost;
            IOLongFunction<WeightOrDocIdSetIterator> weightOrIteratorSupplier;
            // Only collect terms while building the ScorerSupplier when the query exposes a known,
            // bounded term count (e.g. TermInSetQuery, getTermsCount() >= 0). There, collecting is
            // cheap and lets us return a null supplier up-front so a parent BooleanQuery can
            // short-circuit.
            //
            // For queries with an unknown term count (e.g. automaton queries: wildcard / regexp /
            // prefix / range), collecting eagerly can scan the whole term dictionary during
            // ScorerSupplier construction -- a leading wildcard such as "*foo*" cannot seek and must
            // visit every term. That is supposed to be the cheap "planning" phase, and doing it there
            // defeats a parent conjunction's ability to short-circuit (a sibling clause matching no
            // documents can no longer skip this clause before the scan runs). So for an unknown term
            // count we estimate the cost and defer term collection to ScorerSupplier#get().
            if (q.GetTermsCount() >= 0)
            {
                IList<TermAndState> collectedTerms = new List<TermAndState>();
                bool collectResult = CollectTerms(fieldDocCount, termsEnum, collectedTerms);
                if (collectResult)
                {
                    // Return a null supplier if no query terms were in the segment:
                    if (collectedTerms.IsEmpty())
                    {
                        return null;
                    }

                    // TODO: Instead of replicating the cost logic of a BooleanQuery we could consider
                    // rewriting to a BQ eagerly at this point and delegating to its cost method (instead of
                    // lazily rewriting on #get). Not sure what the performance hit would be of doing this
                    // though.
                    long sumTermCost = 0;
                    foreach (TermAndState collectedTerm in collectedTerms)
                    {
                        sumTermCost += collectedTerm.docFreq;
                    }

                    cost = sumTermCost;
                }
                else
                {
                    cost = EstimateCost(terms, q.GetTermsCount());
                }

                weightOrIteratorSupplier = ((leadCost) =>
                {
                    if (collectResult)
                    {
                        return RewriteAsBooleanQuery(context, collectedTerms);
                    }
                    else
                    {
                        // Too many terms to rewrite as a simple bq.
                        // Invoke rewriteInner logic to handle rewriting:
                        return RewriteInner(context, fieldDocCount, terms, termsEnum, collectedTerms, leadCost);
                    }
                });
            }
            else
            {
                cost = EstimateCost(terms, q.GetTermsCount());
                weightOrIteratorSupplier = ((leadCost) =>
                {
                    IList<TermAndState> collectedTerms = new List<TermAndState>();
                    if (CollectTerms(fieldDocCount, termsEnum, collectedTerms))
                    {
                        return RewriteAsBooleanQuery(context, collectedTerms);
                    }
                    else
                    {
                        // Too many terms to rewrite as a simple bq.
                        // Invoke rewriteInner logic to handle rewriting:
                        return RewriteInner(context, fieldDocCount, terms, termsEnum, collectedTerms, leadCost);
                    }
                });
            }

            return new AnonymousScorerSupplier(this, weightOrIteratorSupplier, context, cost);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                WeightOrDocIdSetIterator weightOrIterator = weightOrIteratorSupplier(leadCost);
                Scorer scorer;
                if (weightOrIterator == null)
                {
                    scorer = null;
                }
                else if (weightOrIterator.weight != null)
                {
                    scorer = weightOrIterator.weight.Scorer(context);
                }
                else
                {
                    scorer = this.pclass.ScorerForIterator(weightOrIterator.iterator);
                }

                // It's against the API contract to return a null scorer from a non-null ScoreSupplier.
                // So if our ScoreSupplier was non-null (i.e., thought there might be hits) but we now
                // find that there are actually no hits, we need to return an empty Scorer as opposed
                // to null:
                return Objects.RequireNonNullElseGet(scorer, (() => new ConstantScoreScorer(this.pclass.Score(), this.pclass.scoreMode, DocIdSetIterator.Empty())));
            }

            public override BulkScorer BulkScorer()
            {
                WeightOrDocIdSetIterator weightOrIterator = weightOrIteratorSupplier(long.MaxValue);
                BulkScorer bulkScorer;
                if (weightOrIterator == null)
                {
                    bulkScorer = null;
                }
                else if (weightOrIterator.weight != null)
                {
                    bulkScorer = weightOrIterator.weight.BulkScorer(context);
                }
                else
                {
                    bulkScorer = ConstantScoreScorerSupplier.FromIterator(weightOrIterator.iterator, this.pclass.Score(), this.pclass.scoreMode, context.Reader().MaxDoc()).BulkScorer();
                }

                // It's against the API contract to return a null scorer from a non-null ScoreSupplier.
                // So if our ScoreSupplier was non-null (i.e., thought there might be hits) but we now
                // find that there are actually no hits, we need to return an empty BulkScorer as opposed
                // to null:
                return Objects.RequireNonNullElseGet(bulkScorer, (() => new DefaultBulkScorer(new ConstantScoreScorer(this.pclass.Score(), this.pclass.scoreMode, DocIdSetIterator.Empty()))));
            }

            public override long Cost()
            {
                return cost;
            }

            private readonly RewritingWeight pclass;
            private readonly IOLongFunction<WeightOrDocIdSetIterator> weightOrIteratorSupplier;
            private readonly LeafReaderContext context;
            private readonly long cost;
            public AnonymousScorerSupplier(RewritingWeight pclass, IOLongFunction<WeightOrDocIdSetIterator> weightOrIteratorSupplier, LeafReaderContext context, long cost)
            {
                this.pclass = pclass;
                this.weightOrIteratorSupplier = weightOrIteratorSupplier;
                this.context = context;
                this.cost = cost;
            }
        }

        private delegate
            T IOLongFunction<T>(long arg);

        private static long EstimateCost(Terms terms, long queryTermsCount)
        {
            // Estimate the cost. If the MTQ can provide its term count, we can do a better job
            // estimating.
            // Cost estimation reasoning is:
            // 1. If we don't know how many query terms there are, we assume that every term could be
            //    in the MTQ and estimate the work as the total docs across all terms.
            // 2. If we know how many query terms there are...
            //    2a. Assume every query term matches at least one document (queryTermsCount).
            //    2b. Determine the total number of docs beyond the first one for each term.
            //        That count provides a ceiling on the number of extra docs that could match beyond
            //        that first one. (We omit the first since it's already been counted in 2a).
            // See: LUCENE-10207
            long cost;
            if (queryTermsCount == -1)
            {
                cost = terms.GetSumDocFreq();
            }
            else
            {
                long potentialExtraCost = terms.GetSumDocFreq();
                long indexedTermCount = terms.Size();
                if (indexedTermCount != -1)
                {
                    potentialExtraCost -= indexedTermCount;
                }

                cost = queryTermsCount + potentialExtraCost;
            }

            return cost;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        private readonly AbstractMultiTermQueryConstantScoreWrapper<Q> pclass;
    }
}
