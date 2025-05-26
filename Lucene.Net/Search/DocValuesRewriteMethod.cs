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
public sealed class DocValuesRewriteMethod : MultiTermQuery.RewriteMethod
{
    public override Query Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
    {
        return new ConstantScoreQuery(new MultiTermQueryDocValuesWrapper(query));
    }

    internal class MultiTermQueryDocValuesWrapper : Query
    {
        protected readonly MultiTermQuery query;
        /// <summary>
        /// Wrap a {@link MultiTermQuery} as a Filter.
        /// </summary>
        protected MultiTermQueryDocValuesWrapper(MultiTermQuery query)
        {
            this.query = query;
        }

        public override string ToString(string field)
        {
            // query.toString should be ok for the filter, too, if the query boost is 1.0f
            return query.ToString(field);
        }

        public override bool Equals(object other)
        {
            return SameClassAs(other) && query.Equals(((MultiTermQueryDocValuesWrapper)(other)).query);
        }

        public override int GetHashCode()
        {
            return 31 * ClassHash() + query.GetHashCode();
        }

        /// <summary>
        /// Returns the field name for this query
        /// </summary>
        public string GetField()
        {
            return query.GetField();
        }

        public override void Visit(QueryVisitor visitor)
        {
            if (visitor.AcceptField(query.GetField()))
            {
                visitor.GetSubVisitor(BooleanClause.Occur.FILTER, query);
            }
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight(this, boost, this);
        }

        private sealed class AnonymousTerms : Terms
        {
            public override Org.Apache.Lucene.Index.TermsEnum GetEnumerator()
            {
                return values.TermsEnum();
            }

            public override long GetSumTotalTermFreq()
            {
                throw new NotSupportedException();
            }

            public override long GetSumDocFreq()
            {
                throw new NotSupportedException();
            }

            public override int GetDocCount()
            {
                throw new NotSupportedException();
            }

            public override long Size()
            {
                return -1;
            }

            public override bool HasFreqs()
            {
                return false;
            }

            public override bool HasOffsets()
            {
                return false;
            }

            public override bool HasPositions()
            {
                return false;
            }

            public override bool HasPayloads()
            {
                return false;
            }
        }

        private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
        {
            public override bool Matches()
            {
                return termSet[singleton.OrdValue()];
            }

            public override float MatchCost()
            {
                // lookup in a bitset
                return 3;
            }

            private readonly Org.Apache.Lucene.Search.DocIdSetIterator singleton;
            private readonly // Create a bit set for the "term set" ordinals (these are the terms provided by the
            // query that are actually present in the doc values field). Cannot use FixedBitSet
            // because we require long index (ord):
            LongBitSet termSet;
            private readonly SortedDocValues singleton;
            public AnonymousTwoPhaseIterator(Org.Apache.Lucene.Search.DocIdSetIterator singleton, // Create a bit set for the "term set" ordinals (these are the terms provided by the
            // query that are actually present in the doc values field). Cannot use FixedBitSet
            // because we require long index (ord):
            LongBitSet termSet, SortedDocValues singleton) : base(singleton)
            {
                this.singleton = singleton;
                this.termSet = termSet;
                this.singleton = singleton;
            }
        }

        private sealed class AnonymousTwoPhaseIterator1 : TwoPhaseIterator
        {
            public override bool Matches()
            {
                for (int i = 0; i < values.DocValueCount(); i++)
                {
                    long value = values.NextOrd();
                    if (value > max)
                    {
                        // values are sorted, terminate
                        return false;
                    }
                    else if (termSet[value])
                    {
                        return true;
                    }
                }

                return false;
            }

            public override float MatchCost()
            {
                // lookup in a bitset
                return 3;
            }

            private readonly Org.Apache.Lucene.Search.DocIdSetIterator values;
            private readonly long max;
            private readonly // Create a bit set for the "term set" ordinals (these are the terms provided by the
            // query that are actually present in the doc values field). Cannot use FixedBitSet
            // because we require long index (ord):
            LongBitSet termSet;
            public AnonymousTwoPhaseIterator1(Org.Apache.Lucene.Search.DocIdSetIterator values, long max, // Create a bit set for the "term set" ordinals (these are the terms provided by the
            // query that are actually present in the doc values field). Cannot use FixedBitSet
            // because we require long index (ord):
            LongBitSet termSet) : base(values)
            {
                this.values = values;
                this.max = max;
                this.termSet = termSet;
            }
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                // Create a TermsEnum that will provide the intersection of the terms specified in the
                // query with the values present in the doc values:
                Org.Apache.Lucene.Index.TermsEnum termsEnum = GetTermsEnum(values);
                if (!(termsEnum != null))
                    Debug.Fail("termsEnum!=null");
                if (termsEnum.Next() == null)
                {
                    // no matching terms
                    return new ConstantScoreScorer(Score(), scoreMode, DocIdSetIterator.Empty());
                }

                // Leverage a DV skipper if one was indexed for the field:
                DocValuesSkipper skipper = context.Reader().GetDocValuesSkipper(this.pclass.query.field);
                // Create a bit set for the "term set" ordinals (these are the terms provided by the
                // query that are actually present in the doc values field). Cannot use FixedBitSet
                // because we require long index (ord):
                LongBitSet termSet = new LongBitSet(values.GetValueCount());
                long minOrd = termsEnum.Ord();
                if (!(minOrd >= 0))
                    Debug.Fail("minOrd>=0");
                long maxOrd = -1;
                do
                {
                    long ord = termsEnum.Ord();
                    if (!(ord >= 0 && ord > maxOrd))
                        Debug.Fail("ord>=0&&ord>maxOrd");
                    maxOrd = ord;
                    termSet.Set(ord);
                }
                while (termsEnum.Next() != null);
                if (skipper != null && (minOrd > skipper.MaxValue() || maxOrd < skipper.MinValue()))
                {
                    return new ConstantScoreScorer(Score(), scoreMode, DocIdSetIterator.Empty());
                }

                SortedDocValues singleton = DocValues.UnwrapSingleton(values);
                TwoPhaseIterator iterator;
                long max = maxOrd;
                if (singleton != null)
                {
                    iterator = new AnonymousTwoPhaseIterator(singleton, termSet, singleton);
                }
                else
                {
                    iterator = new AnonymousTwoPhaseIterator1(values, max, termSet);
                }

                if (skipper != null)
                {
                    iterator = new DocValuesRangeIterator(iterator, skipper, minOrd, maxOrd, true);
                }

                return new ConstantScoreScorer(Score(), scoreMode, iterator);
            }

            public override long Cost()
            {
                // We have no prior knowledge of how many docs might match for any given query term,
                // so we assume that all docs with a value could be a match:
                return values.Cost();
            }

            private readonly AnonymousConstantScoreWeight pclass;
            private readonly SortedSetDocValues values;
            private readonly LeafReaderContext context;
            public AnonymousScorerSupplier(AnonymousConstantScoreWeight pclass, SortedSetDocValues values, LeafReaderContext context)
            {
                this.pclass = pclass;
                this.values = values;
                this.context = context;
            }
        }

        private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
        {
            public override Matches Matches(LeafReaderContext context, int doc)
            {
                SortedSetDocValues values = DocValues.GetSortedSet(context.Reader(), this.pclass.query.field);
                return MatchesUtils.ForField(this.pclass.query.field, (() => DisjunctionMatchesIterator.FromTermsEnum(context, doc, this.pclass.query, this.pclass.query.field, GetTermsEnum(values))));
            }

            /// <summary>
            /// Create a TermsEnum that provides the intersection of the query terms with the terms
            /// present in the doc values.
            /// </summary>
            private Org.Apache.Lucene.Index.TermsEnum GetTermsEnum(SortedSetDocValues values)
            {
                return this.pclass.query.GetTermsEnum(new AnonymousTerms());
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                SortedSetDocValues values = DocValues.GetSortedSet(context.Reader(), this.pclass.query.field);
                if (values.GetValueCount() == 0)
                {
                    // no values/docs so nothing can match
                    return null;
                }

                return new AnonymousScorerSupplier(this, values, context);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return DocValues.IsCacheable(ctx, this.pclass.query.field);
            }

            private readonly Org.Apache.Lucene.Search.Query query;
            private readonly float boost;
            private readonly MultiTermQueryDocValuesWrapper pclass;
            public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, MultiTermQueryDocValuesWrapper pclass) : base(query, boost)
            {
                this.boost = boost;
                this.pclass = pclass;
            }
        }
    }

    public override bool Equals(object other)
    {
        return other != null && GetType() == other.GetType();
    }

    public override int GetHashCode()
    {
        return 641;
    }
}