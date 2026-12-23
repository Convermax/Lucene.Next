using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search;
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

namespace Lucene.Queries.Spans;
public class SpanMultiTermQueryWrapper<Q> : SpanQuery
    where Q: MultiTermQuery
{
    protected readonly Q query;
    private SpanRewriteMethod rewriteMethod;
    /// <summary>
    /// Create a new SpanMultiTermQueryWrapper.
    /// </summary>
    /// <param name = "query">Query to wrap.</param>
    public SpanMultiTermQueryWrapper(Q query)
    {
        this.query = Objects.RequireNonNull(query);
        this.rewriteMethod = SelectRewriteMethod(query);
    }

    private static SpanRewriteMethod SelectRewriteMethod(MultiTermQuery query)
    {
        MultiTermQuery.RewriteMethod method = query.GetRewriteMethod();
        if (method is TopTermsRewrite topTerms)
        {
            int pqsize = topTerms.GetSize();
            return new TopTermsSpanBooleanQueryRewrite(pqsize);
        }
        else
        {
            return SCORING_SPAN_QUERY_REWRITE;
        }
    }

    /// <summary>
    /// Expert: returns the rewriteMethod
    /// </summary>
    public SpanRewriteMethod GetRewriteMethod()
    {
        return rewriteMethod;
    }

    /// <summary>
    /// Expert: sets the rewrite method. This only makes sense to be a span rewrite method.
    /// </summary>
    public void SetRewriteMethod(SpanRewriteMethod rewriteMethod)
    {
        this.rewriteMethod = rewriteMethod;
    }

    public override string GetField()
    {
        return query.GetField();
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        throw new ArgumentException("Rewrite first!");
    }

    /// <summary>
    /// Returns the wrapped query
    /// </summary>
    public virtual Query GetWrappedQuery()
    {
        return query;
    }

    public override string ToString(string field)
    {
        StringBuilder builder = new StringBuilder();
        builder.Append("SpanMultiTermQueryWrapper(");
        // NOTE: query.toString must be placed in a temp local to avoid compile errors on Java 8u20
        // see
        // https://bugs.openjdk.java.net/browse/JDK-8056984?page=com.atlassian.streams.streams-jira-plugin:activity-stream-issue-tab
        string queryStr = query.ToString(field);
        builder.Append(queryStr);
        builder.Append(")");
        return builder.ToString();
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        return rewriteMethod.Rewrite(indexSearcher, query);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(query.GetField()))
        {
            query.Visit(visitor.GetSubVisitor(Occur.MUST, this));
        }
    }

    public override int GetHashCode()
    {
        return ClassHash() * 31 + query.GetHashCode();
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && query.Equals(((SpanMultiTermQueryWrapper<Q>)(other)).query);
    }

    /// <summary>
    /// Abstract class that defines how the query is rewritten.
    /// </summary>
    public abstract class SpanRewriteMethod : MultiTermQuery.RewriteMethod
    {
        public abstract override SpanQuery Rewrite(IndexSearcher indexSearcher, MultiTermQuery query);
    }

    /// <summary>
    /// A rewrite method that first translates each term into a SpanTermQuery in a {@link Occur#SHOULD}
    /// clause in a BooleanQuery, and keeps the scores as computed by the query.
    /// </summary>
    /// <remarks>@see#setRewriteMethod</remarks>
    public static readonly SpanRewriteMethod SCORING_SPAN_QUERY_REWRITE = new AnonymousSpanRewriteMethod();
    private sealed class AnonymousScoringRewrite : ScoringRewrite<IList<SpanQuery>>
    {
        protected override IList<SpanQuery> GetTopLevelBuilder()
        {
            return new List<SpanQuery>();
        }

        protected override Query Build(IList<SpanQuery> builder)
        {
            return new SpanOrQuery(builder.ToArray());
        }

        protected override void CheckMaxClauseCount(int count)
        {
        }

        protected override void AddClause(IList<SpanQuery> topLevel, Term term, int docCount, float boost, TermStates states)
        {
            SpanTermQuery q = new SpanTermQuery(term, states);
            topLevel.Add(q);
        }
    }

    private sealed class AnonymousSpanRewriteMethod : SpanRewriteMethod
    {
        private readonly ScoringRewrite<IList<SpanQuery>> @delegate = new AnonymousScoringRewrite();
        public override SpanQuery Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
        {
            return (SpanQuery)(@delegate.Rewrite(indexSearcher, query));
        }
    }

    /// <summary>
    /// A rewrite method that first translates each term into a SpanTermQuery in a {@link Occur#SHOULD}
    /// clause in a BooleanQuery, and keeps the scores as computed by the query.
    /// 
    /// <p>This rewrite method only uses the top scoring terms so it will not overflow the boolean max
    /// clause count.
    /// </summary>
    /// <remarks>@see#setRewriteMethod</remarks>
    public sealed class TopTermsSpanBooleanQueryRewrite : SpanRewriteMethod
    {
        private readonly TopTermsRewrite<IList<SpanQuery>> @delegate;
        /// <summary>
        /// Create a TopTermsSpanBooleanQueryRewrite for at most <code>size</code> terms.
        /// </summary>
        public TopTermsSpanBooleanQueryRewrite(int size)
        {
            @delegate = new AnonymousTopTermsRewrite(size);
        }

        private sealed class AnonymousTopTermsRewrite : TopTermsRewrite<IList<SpanQuery>>
        {
            public AnonymousTopTermsRewrite(int size) : base(size)
            {
            }

            protected override int GetMaxSize()
            {
                return int.MaxValue;
            }

            protected override IList<SpanQuery> GetTopLevelBuilder()
            {
                return new List<SpanQuery>();
            }

            protected override Query Build(IList<SpanQuery> builder)
            {
                return new SpanOrQuery(builder.ToArray());
            }

            protected override void AddClause(IList<SpanQuery> topLevel, Term term, int docFreq, float boost, TermStates states)
            {
                SpanTermQuery q = new SpanTermQuery(term, states);
                topLevel.Add(q);
            }
        }

        /// <summary>
        /// return the maximum priority queue size
        /// </summary>
        public int GetSize()
        {
            return @delegate.GetSize();
        }

        public override SpanQuery Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
        {
            return (SpanQuery)(@delegate.Rewrite(indexSearcher, query));
        }

        public override int GetHashCode()
        {
            return 31 * @delegate.GetHashCode();
        }

        public override bool Equals(object obj)
        {
            if (this == obj)
                return true;
            if (obj == null)
                return false;
            if (GetType() != obj.GetType())
                return false;
            TopTermsSpanBooleanQueryRewrite other = (TopTermsSpanBooleanQueryRewrite)(obj);
            return @delegate.Equals(other.@delegate);
        }
    }

    /// <summary>
    /// A rewrite method that translates each term into a SpanTermQuery within a {@link SpanOrQuery},
    /// but retains only the most frequent terms so it will not overflow the boolean max clause count.
    ///
    /// <p>Unlike {@link TopTermsSpanBooleanQueryRewrite}, which keeps the top terms by boost, this
    /// method ranks terms by their index statistics — document frequency, optionally breaking
    /// ties by total term frequency — and keeps the {@code maxSize} most frequent ones.
    /// </summary>
    /// <remarks>@see #SetRewriteMethod</remarks>
    public sealed class FrequentTermsSpanBooleanQueryRewrite : SpanRewriteMethod
    {
        public sealed class ScoreTerm
        {
            public readonly Term term;
            public readonly TermStates termState;

            public ScoreTerm(Term term, TermStates termState)
            {
                this.term = term;
                this.termState = termState;
            }
        }

        public static readonly IComparer<ScoreTerm> DF_ORDER = Comparator.ComparingInt<ScoreTerm>(st => st.termState.DocFreq());

        public static readonly IComparer<ScoreTerm> DF_THEN_TTF_ORDER = Comparator.ComparingInt<ScoreTerm>(st => st.termState.DocFreq()).ThenComparingLong(st => st.termState.TotalTermFreq());

        private readonly int maxSize;
        private readonly IComparer<ScoreTerm> order;
        private readonly ScoringRewrite<PriorityQueue<ScoreTerm>> @delegate;

        public FrequentTermsSpanBooleanQueryRewrite(int maxSize) : this(maxSize, DF_ORDER)
        {
        }

        public FrequentTermsSpanBooleanQueryRewrite(int maxSize, IComparer<ScoreTerm> order)
        {
            this.maxSize = maxSize;
            this.order = order;
            this.@delegate = new AnonymousFrequentScoringRewrite(maxSize, order);
        }

        private sealed class AnonymousFrequentScoringRewrite : ScoringRewrite<PriorityQueue<ScoreTerm>>
        {
            private readonly int maxSize;
            private readonly IComparer<ScoreTerm> order;

            public AnonymousFrequentScoringRewrite(int maxSize, IComparer<ScoreTerm> order)
            {
                this.maxSize = maxSize;
                this.order = order;
            }

            protected override PriorityQueue<ScoreTerm> GetTopLevelBuilder()
            {
                return PriorityQueue.UsingComparator(maxSize, order);
            }

            protected override Query Build(PriorityQueue<ScoreTerm> builder)
            {
                SpanQuery[] result = new SpanQuery[builder.Size()];
                for (int pos = 0; pos < result.Length; pos++)
                {
                    ScoreTerm st = builder.Pop();
                    result[pos] = new SpanTermQuery(st.term, st.termState);
                }
                return new SpanOrQuery(result);
            }

            protected override void CheckMaxClauseCount(int count)
            {
                // no-op: the priority queue already bounds the number of retained terms
            }

            protected override void AddClause(PriorityQueue<ScoreTerm> topLevel, Term term, int docCount, float boost, TermStates states)
            {
                topLevel.InsertWithOverflow(new ScoreTerm(term, states));
            }
        }

        public int GetMaxSize()
        {
            return maxSize;
        }

        public override SpanQuery Rewrite(IndexSearcher indexSearcher, MultiTermQuery query)
        {
            return (SpanQuery)@delegate.Rewrite(indexSearcher, query);
        }

        public override int GetHashCode()
        {
            return 31 * (31 + maxSize) + order.GetHashCode();
        }

        public override bool Equals(object obj)
        {
            if (this == obj)
                return true;
            if (obj == null || GetType() != obj.GetType())
                return false;
            FrequentTermsSpanBooleanQueryRewrite other = (FrequentTermsSpanBooleanQueryRewrite)obj;
            return maxSize == other.maxSize && order.Equals(other.order);
        }
    }
}