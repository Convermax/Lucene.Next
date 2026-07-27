using Lucene.Index;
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
        internal MultiTermQueryDocValuesWrapper(MultiTermQuery query)
        {
            this.query = query;
        }

        public override string ToString(string field)
        {
            // query.toString should be ok for the filter, too, if the query boost is 1.0f
            return query.ToString(field);
        }

        public override bool Equals(Query other)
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
            return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
        }

        private sealed class AnonymousTerms : Terms
        {
            private SortedSetDocValues values;

            public AnonymousTerms(SortedSetDocValues values)
            {
                this.values = values;
            }

            public override Lucene.Index.TermsEnum GetEnumerator()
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

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                // Create a TermsEnum that will provide the intersection of the terms specified in the
                // query with the values present in the doc values:
                Lucene.Index.TermsEnum termsEnum = this.aclass.GetTermsEnum(values);
                if (!(termsEnum != null))
                    Debug.Fail("termsEnum!=null");
                // Leverage a DV skipper if one was indexed for the field:
                DocValuesSkipper skipper = context.Reader().GetDocValuesSkipper(this.pclass.query.field);
                SortedDocValues singleton = DocValues.UnwrapSingleton(values);
                return singleton == null ? new ConstantScoreScorer(this.aclass.Score(), scoreMode, DocValuesRangeIterator.ForOrdinalSet(values, skipper, termsEnum)) : new ConstantScoreScorer(this.aclass.Score(), scoreMode, DocValuesRangeIterator.ForOrdinalSet(singleton, skipper, termsEnum));
            }

            public override long Cost()
            {
                // We have no prior knowledge of how many docs might match for any given query term,
                // so we assume that all docs with a value could be a match:
                return values.Cost();
            }

            private readonly AnonymousConstantScoreWeight aclass;
            private readonly ScoreMode scoreMode;
            private readonly MultiTermQueryDocValuesWrapper pclass;
            private readonly SortedSetDocValues values;
            private readonly LeafReaderContext context;
            public AnonymousScorerSupplier(AnonymousConstantScoreWeight aclass, SortedSetDocValues values, LeafReaderContext context, ScoreMode scoreMode, MultiTermQueryDocValuesWrapper pclass)
            {
                this.aclass = aclass;
                this.values = values;
                this.context = context;
                this.scoreMode = scoreMode;
                this.pclass = pclass;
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
            internal Lucene.Index.TermsEnum GetTermsEnum(SortedSetDocValues values)
            {
                return this.pclass.query.GetTermsEnum(new AnonymousTerms(values));
            }

            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                SortedSetDocValues values = DocValues.GetSortedSet(context.Reader(), this.pclass.query.field);
                if (values.GetValueCount() == 0)
                {
                    // no values/docs so nothing can match
                    return null;
                }

                return new AnonymousScorerSupplier(this, values, context, scoreMode, this.pclass);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return DocValues.IsCacheable(ctx, this.pclass.query.field);
            }

            internal readonly MultiTermQueryDocValuesWrapper query;
            private readonly float boost;
            internal readonly MultiTermQueryDocValuesWrapper pclass;
            private readonly ScoreMode scoreMode;

            public AnonymousConstantScoreWeight(MultiTermQueryDocValuesWrapper query, float boost, MultiTermQueryDocValuesWrapper pclass, ScoreMode scoreMode) : base(query, boost)
            {
                this.boost = boost;
                this.pclass = pclass;
                this.scoreMode = scoreMode;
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