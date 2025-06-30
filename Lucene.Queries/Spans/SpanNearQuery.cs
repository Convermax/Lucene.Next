using Lucene.Index;
using Lucene.Search;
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
public class SpanNearQuery : SpanQuery, ICloneable
{
    /// <summary>
    /// A builder for SpanNearQueries
    /// </summary>
    public class Builder
    {
        private readonly bool ordered;
        private readonly string field;
        private readonly IList<SpanQuery> clauses = new LinkedList();
        private int slop;
        /// <summary>
        /// Construct a new builder
        /// </summary>
        /// <param name = "field">the field to search in</param>
        /// <param name = "ordered">whether or not clauses must be in-order to match</param>
        public Builder(string field, bool ordered)
        {
            this.field = field;
            this.ordered = ordered;
        }

        /// <summary>
        /// Add a new clause
        /// </summary>
        public virtual Lucene.Search.BooleanQuery.Builder AddClause(SpanQuery clause)
        {
            if (Objects.Equals(clause.GetField(), field) == false)
                throw new ArgumentException("Cannot add clause " + clause + " to SpanNearQuery for field " + field);
            this.clauses.Add(clause);
            return this;
        }

        /// <summary>
        /// Add a gap after the previous clause of a defined width
        /// </summary>
        public virtual Lucene.Search.BooleanQuery.Builder AddGap(int width)
        {
            if (!ordered)
                throw new ArgumentException("Gaps can only be added to ordered near queries");
            this.clauses.Add(new SpanGapQuery(field, width));
            return this;
        }

        /// <summary>
        /// Set the slop for this query
        /// </summary>
        public virtual Lucene.Search.BooleanQuery.Builder SetSlop(int slop)
        {
            this.slop = slop;
            return this;
        }

        /// <summary>
        /// Build the query
        /// </summary>
        public virtual SpanNearQuery Build()
        {
            return new SpanNearQuery(clauses.ToArray(new SpanQuery[clauses.Count]), slop, ordered);
        }
    }

    /// <summary>
    /// Returns a {@link Builder} for an ordered query on a particular field
    /// </summary>
    public static Lucene.Search.BooleanQuery.Builder NewOrderedNearQuery(string field)
    {
        return new Lucene.Search.BooleanQuery.Builder(field, true);
    }

    /// <summary>
    /// Returns a {@link Builder} for an unordered query on a particular field
    /// </summary>
    public static Lucene.Search.BooleanQuery.Builder NewUnorderedNearQuery(string field)
    {
        return new Lucene.Search.BooleanQuery.Builder(field, false);
    }

    protected IList<SpanQuery> clauses;
    protected int slop;
    protected bool inOrder;
    protected string field;
    /// <summary>
    /// Construct a SpanNearQuery. Matches spans matching a span from each clause, with up to <code>
    /// slop</code> total unmatched positions between them. <br>
    /// When <code>inOrder</code> is true, the spans from each clause must be in the same order as in
    /// <code>clauses</code> and must be non-overlapping. <br>
    /// When <code>inOrder</code> is false, the spans from each clause need not be ordered and may
    /// overlap.
    /// </summary>
    /// <param name = "clausesIn">the clauses to find near each other, in the same field, at least 2.</param>
    /// <param name = "slop">The slop value</param>
    /// <param name = "inOrder">true if order is important</param>
    public SpanNearQuery(SpanQuery[] clausesIn, int slop, bool inOrder)
    {
        this.clauses = new List(clausesIn.Length);
        foreach (SpanQuery clause in clausesIn)
        {
            if (this.field == null)
            {
                // check field
                this.field = clause.GetField();
            }
            else if (clause.GetField() != null && !clause.GetField().Equals(field))
            {
                throw new ArgumentException("Clauses must have same field.");
            }

            this.clauses.Add(clause);
        }

        this.slop = slop;
        this.inOrder = inOrder;
    }

    /// <summary>
    /// Return the clauses whose spans are matched.
    /// </summary>
    public virtual SpanQuery[] GetClauses()
    {
        return clauses.ToArray(new SpanQuery[clauses.Count]);
    }

    /// <summary>
    /// Return the maximum number of intervening unmatched positions permitted.
    /// </summary>
    public virtual int GetSlop()
    {
        return slop;
    }

    /// <summary>
    /// Return true if matches are required to be in-order.
    /// </summary>
    public virtual bool IsInOrder()
    {
        return inOrder;
    }

    public override string GetField()
    {
        return field;
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("spanNear([");
        IEnumerator<SpanQuery> i = clauses.GetEnumerator();
        while (i.HasNext())
        {
            SpanQuery clause = i.Next();
            buffer.Append(clause.ToString(field));
            if (i.HasNext())
            {
                buffer.Append(", ");
            }
        }

        buffer.Append("], ");
        buffer.Append(slop);
        buffer.Append(", ");
        buffer.Append(inOrder);
        buffer.Append(")");
        return buffer.ToString();
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        IList<SpanWeight> subWeights = new List();
        foreach (SpanQuery q in clauses)
        {
            subWeights.Add(q.CreateWeight(searcher, scoreMode, boost));
        }

        return new SpanNearWeight(subWeights, searcher, scoreMode.NeedsScores() ? GetTermStates(subWeights) : null, boost);
    }

    /// <summary>
    /// Creates SpanNearQuery scorer instances
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class SpanNearWeight : SpanWeight
    {
        internal readonly IList<SpanWeight> subWeights;
        public SpanNearWeight(IList<SpanWeight> subWeights, IndexSearcher searcher, Dictionary<Term, TermStates> terms, float boost) : base(this, searcher, terms, boost)
        {
            this.subWeights = subWeights;
        }

        public override void ExtractTermStates(Dictionary<Term, TermStates> contexts)
        {
            foreach (SpanWeight w in subWeights)
            {
                w.ExtractTermStates(contexts);
            }
        }

        public override Spans GetSpans(LeafReaderContext context, Postings requiredPostings)
        {
            Terms terms = context.Reader().Terms(field);
            if (terms == null)
            {
                // field does not exist
                return null;
            }

            List<Spans> subSpans = new List(this.pclass.clauses.Count);
            foreach (SpanWeight w in subWeights)
            {
                Spans subSpan = w.GetSpans(context, requiredPostings);
                if (subSpan != null)
                {
                    subSpans.Add(subSpan);
                }
                else
                {
                    // all required
                    return null;
                }
            }

            // all NearSpans require at least two subSpans
            return (!this.pclass.inOrder) ? new NearSpansUnordered(this.pclass.slop, subSpans) : new NearSpansOrdered(this.pclass.slop, subSpans);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            foreach (Weight w in subWeights)
            {
                if (w.IsCacheable(ctx) == false)
                    return false;
            }

            return true;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            Spans spans = GetSpans(context, Postings.POSITIONS);
            if (spans == null)
            {
                return null;
            }

            LeafSimScorer docScorer = GetSimScorer(context);
            var scorer = new SpanScorer(spans, docScorer);
            return new DefaultScorerSupplier(scorer);
        }

        private readonly SpanNearQuery pclass;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        bool actuallyRewritten = false;
        IList<SpanQuery> rewrittenClauses = new List();
        for (int i = 0; i < clauses.Count; i++)
        {
            SpanQuery c = clauses[i];
            SpanQuery query = (SpanQuery)(c.Rewrite(indexSearcher));
            actuallyRewritten |= query != c;
            rewrittenClauses.Add(query);
        }

        if (actuallyRewritten)
        {
            try
            {
                SpanNearQuery rewritten = (SpanNearQuery)(Clone());
                rewritten.clauses = rewrittenClauses;
                return rewritten;
            }
            catch (CloneNotSupportedException e)
            {
                throw new InvalidOperationException(e);
            }
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(GetField()) == false)
        {
            return;
        }

        QueryVisitor v = visitor.GetSubVisitor(BooleanClause.Occur.MUST, this);
        foreach (SpanQuery clause in clauses)
        {
            clause.Visit(v);
        }
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && EqualsTo(GetType().Cast(other));
    }

    private bool EqualsTo(SpanNearQuery other)
    {
        return inOrder == other.inOrder && slop == other.slop && clauses.Equals(other.clauses);
    }

    public override int GetHashCode()
    {
        int result = ClassHash();
        result ^= clauses.GetHashCode();
        result += slop;
        int fac = 1 + (inOrder ? 8 : 4);
        return fac * result;
    }

    private class SpanGapQuery : SpanQuery
    {
        private readonly string field;
        private readonly int width;
        public SpanGapQuery(string field, int width)
        {
            this.field = field;
            this.width = width;
        }

        public override string GetField()
        {
            return field;
        }

        public override void Visit(QueryVisitor visitor)
        {
            visitor.VisitLeaf(this);
        }

        public override string ToString(string field)
        {
            return "SpanGap(" + field + ":" + width + ")";
        }

        public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new SpanGapWeight(searcher, boost);
        }

        private class SpanGapWeight : SpanWeight
        {
            internal SpanGapWeight(IndexSearcher searcher, float boost) : base(this, searcher, null, boost)
            {
            }

            public override void ExtractTermStates(Dictionary<Term, TermStates> contexts)
            {
            }

            public override Spans GetSpans(LeafReaderContext ctx, Postings requiredPostings)
            {
                return new GapSpans(this.pclass.width);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return true;
            }

            private readonly SpanGapQuery pclass;
        }

        public override bool Equals(object other)
        {
            return SameClassAs(other) && EqualsTo(this.pclass.GetType().Cast(other));
        }

        private bool EqualsTo(SpanGapQuery other)
        {
            return width == other.width && field.Equals(other.field);
        }

        public override int GetHashCode()
        {
            int result = ClassHash();
            result -= 7 * width;
            return result * 15 - field.GetHashCode();
        }

        private readonly SpanNearQuery pclass;
    }

    internal class GapSpans : Spans
    {
        internal int doc = -1;
        internal int pos = -1;
        internal readonly int width;
        internal GapSpans(int width)
        {
            this.width = width;
        }

        public override int NextStartPosition()
        {
            return ++pos;
        }

        public virtual int SkipToPosition(int position)
        {
            return pos = position;
        }

        public override int StartPosition()
        {
            return pos;
        }

        public override int EndPosition()
        {
            return pos + width;
        }

        public override int Width()
        {
            return width;
        }

        public override void Collect(SpanCollector collector)
        {
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            pos = -1;
            return ++doc;
        }

        public override int Advance(int target)
        {
            pos = -1;
            return doc = target;
        }

        public override long Cost()
        {
            return 0;
        }

        public override float PositionsCost()
        {
            return 0;
        }
    }

    public object Clone()
    {
        throw new NotImplementedException();
    }
}