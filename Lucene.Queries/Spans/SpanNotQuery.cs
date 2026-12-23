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
using System.Globalization;

namespace Lucene.Queries.Spans;
public sealed class SpanNotQuery : SpanQuery
{
    private SpanQuery include;
    private SpanQuery exclude;
    private readonly int pre;
    private readonly int post;
    /// <summary>
    /// Construct a SpanNotQuery matching spans from <code>include</code> which have no overlap with
    /// spans from <code>exclude</code>.
    /// </summary>
    public SpanNotQuery(SpanQuery include, SpanQuery exclude) : this(include, exclude, 0, 0)
    {
    }

    /// <summary>
    /// Construct a SpanNotQuery matching spans from <code>include</code> which have no overlap with
    /// spans from <code>exclude</code> within <code>dist</code> tokens of <code>include</code>.
    /// Inversely, a negative <code>dist</code> value may be used to specify a certain amount of
    /// allowable overlap.
    /// </summary>
    public SpanNotQuery(SpanQuery include, SpanQuery exclude, int dist) : this(include, exclude, dist, dist)
    {
    }

    /// <summary>
    /// Construct a SpanNotQuery matching spans from <code>include</code> which have no overlap with
    /// spans from <code>exclude</code> within <code>pre</code> tokens before or <code>post</code>
    /// tokens of <code>include</code>. Inversely, negative values for <code>pre</code> and/or <code>
    /// post</code> allow a certain amount of overlap to occur.
    /// </summary>
    public SpanNotQuery(SpanQuery include, SpanQuery exclude, int pre, int post)
    {
        this.include = Objects.RequireNonNull(include);
        this.exclude = Objects.RequireNonNull(exclude);
        this.pre = pre;
        this.post = post;
        if (include.GetField() != null && exclude.GetField() != null && !include.GetField().Equals(exclude.GetField()))
            throw new ArgumentException("Clauses must have same field.");
    }

    /// <summary>
    /// Return the SpanQuery whose matches are filtered.
    /// </summary>
    public SpanQuery GetInclude()
    {
        return include;
    }

    /// <summary>
    /// Return the SpanQuery whose matches must not overlap those returned.
    /// </summary>
    public SpanQuery GetExclude()
    {
        return exclude;
    }

    public override string GetField()
    {
        return include.GetField();
    }

    public override string ToString(string field)
    {
        StringBuilder buffer = new StringBuilder();
        buffer.Append("spanNot(");
        buffer.Append(include.ToString(field));
        buffer.Append(", ");
        buffer.Append(exclude.ToString(field));
        buffer.Append(", ");
        buffer.Append(Convert.ToString(pre, CultureInfo.InvariantCulture));
        buffer.Append(", ");
        buffer.Append(Convert.ToString(post, CultureInfo.InvariantCulture));
        buffer.Append(")");
        return buffer.ToString();
    }

    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        SpanWeight includeWeight = include.CreateWeight(searcher, scoreMode, boost);
        SpanWeight excludeWeight = exclude.CreateWeight(searcher, ScoreMode.COMPLETE_NO_SCORES, boost);
        return new SpanNotWeight(this, searcher, scoreMode.NeedsScores() ? GetTermStates(includeWeight) : null, includeWeight, excludeWeight, boost);
    }

    /// <summary>
    /// Creates SpanNotQuery scorer instances
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class SpanNotWeight : SpanWeight
    {
        internal readonly SpanWeight includeWeight;
        internal readonly SpanWeight excludeWeight;
        public SpanNotWeight(SpanNotQuery pclass, IndexSearcher searcher, IDictionary<Term, TermStates> terms, SpanWeight includeWeight, SpanWeight excludeWeight, float boost) : base(pclass, searcher, terms, boost)
        {
            this.pclass = pclass;
            this.includeWeight = includeWeight;
            this.excludeWeight = excludeWeight;
        }

        public override void ExtractTermStates(IDictionary<Term, TermStates> contexts)
        {
            includeWeight.ExtractTermStates(contexts);
        }

        public override Spans GetSpans(LeafReaderContext context, Postings requiredPostings)
        {
            Spans includeSpans = includeWeight.GetSpans(context, requiredPostings);
            if (includeSpans == null)
            {
                return null;
            }

            Spans excludeSpans = excludeWeight.GetSpans(context, requiredPostings);
            if (excludeSpans == null)
            {
                return includeSpans;
            }

            TwoPhaseIterator excludeTwoPhase = excludeSpans.AsTwoPhaseIterator();
            DocIdSetIterator excludeApproximation = excludeTwoPhase == null ? null : excludeTwoPhase.Approximation();
            return new AnonymousFilterSpans(includeSpans, this, excludeSpans, excludeTwoPhase, excludeApproximation);
        }

        private sealed class AnonymousFilterSpans : FilterSpans
        {
            // last document we have checked matches() against for the exclusion, and failed
            // when using approximations, so we don't call it again, and pass thru all inclusions.
            internal int lastApproxDoc = -1;
            internal bool lastApproxResult = false;
            protected override AcceptStatus Accept(Spans candidate)
            {
                // TODO: this logic is ugly and sneaky, can we clean it up?
                int doc = candidate.DocID();
                if (doc > excludeSpans.DocID())
                {
                    // catch up 'exclude' to the current doc
                    if (excludeTwoPhase != null)
                    {
                        if (excludeApproximation.Advance(doc) == doc)
                        {
                            lastApproxDoc = doc;
                            lastApproxResult = excludeTwoPhase.Matches();
                        }
                    }
                    else
                    {
                        excludeSpans.Advance(doc);
                    }
                }
                else if (excludeTwoPhase != null && doc == excludeSpans.DocID() && doc != lastApproxDoc)
                {
                    // excludeSpans already sitting on our candidate doc, but matches not called yet.
                    lastApproxDoc = doc;
                    lastApproxResult = excludeTwoPhase.Matches();
                }

                if (doc != excludeSpans.DocID() || (doc == lastApproxDoc && lastApproxResult == false))
                {
                    return AcceptStatus.YES;
                }

                if (excludeSpans.StartPosition() == -1)
                {
                    // init exclude start position if needed
                    excludeSpans.NextStartPosition();
                }

                while (excludeSpans.EndPosition() <= candidate.StartPosition() - this.pclass.pclass.pre)
                {
                    // exclude end position is before a possible exclusion
                    if (excludeSpans.NextStartPosition() == NO_MORE_POSITIONS)
                    {
                        // no more exclude at current doc.
                        return AcceptStatus.YES;
                    }
                }

                // exclude end position far enough in current doc, check start position:
                if (excludeSpans.StartPosition() - this.pclass.pclass.post >= candidate.EndPosition())
                {
                    return AcceptStatus.YES;
                }
                else
                {
                    return AcceptStatus.NO;
                }
            }

            private readonly Lucene.Queries.Spans.Spans includeSpans;
            private readonly SpanNotWeight pclass;
            private readonly Spans excludeSpans;
            private readonly TwoPhaseIterator excludeTwoPhase;
            private readonly DocIdSetIterator excludeApproximation;
            public AnonymousFilterSpans(Lucene.Queries.Spans.Spans includeSpans, SpanNotWeight pclass, Spans excludeSpans, TwoPhaseIterator excludeTwoPhase, DocIdSetIterator excludeApproximation) : base(includeSpans)
            {
                this.includeSpans = includeSpans;
                this.pclass = pclass;
                this.excludeSpans = excludeSpans;
                this.excludeTwoPhase = excludeTwoPhase;
                this.excludeApproximation = excludeApproximation;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return includeWeight.IsCacheable(ctx) && excludeWeight.IsCacheable(ctx);
        }

        private readonly SpanNotQuery pclass;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        SpanQuery rewrittenInclude = (SpanQuery)(include.Rewrite(indexSearcher));
        SpanQuery rewrittenExclude = (SpanQuery)(exclude.Rewrite(indexSearcher));
        if (rewrittenInclude != include || rewrittenExclude != exclude)
        {
            return new SpanNotQuery(rewrittenInclude, rewrittenExclude, pre, post);
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(GetField()))
        {
            include.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
            exclude.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST_NOT, this));
        }
    }

    /// <summary>
    /// Returns true iff <code>o</code> is equal to this.
    /// </summary>
    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((SpanNotQuery)(other));
    }

    private bool EqualsTo(SpanNotQuery other)
    {
        return include.Equals(other.include) && exclude.Equals(other.exclude) && pre == other.pre && post == other.post;
    }

    public override int GetHashCode()
    {
        int h = ClassHash();
        h = Integer.RotateLeft(h, 1);
        h ^= include.GetHashCode();
        h = Integer.RotateLeft(h, 1);
        h ^= exclude.GetHashCode();
        h = Integer.RotateLeft(h, 1);
        h ^= pre;
        h = Integer.RotateLeft(h, 1);
        h ^= post;
        return h;
    }
}