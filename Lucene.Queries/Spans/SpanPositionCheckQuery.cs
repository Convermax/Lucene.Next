using Lucene.Index;
using static Lucene.Queries.Spans.FilterSpans;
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
public abstract class SpanPositionCheckQuery : SpanQuery, ICloneable
{
    protected SpanQuery match;
    public SpanPositionCheckQuery(SpanQuery match)
    {
        this.match = Objects.RequireNonNull(match);
    }

    /// <summary>
    /// </summary>
    /// <returns>the SpanQuery whose matches are filtered.</returns>
    public virtual SpanQuery GetMatch()
    {
        return match;
    }

    public override string GetField()
    {
        return match.GetField();
    }

    /// <summary>
    /// Implementing classes are required to return whether the current position is a match for the
    /// passed in "match" {@link SpanQuery}.
    /// 
    /// <p>This is only called if the underlying last {@link Spans#nextStartPosition()} for the match
    /// indicated a valid start position.
    /// </summary>
    /// <param name = "spans">The {@link Spans} instance, positioned at the spot to check</param>
    /// <returns>whether the match is accepted, rejected, or rejected and should move to the next doc.</returns>
    /// <remarks>@seeSpans#nextDoc()</remarks>
    protected abstract AcceptStatus AcceptPosition(Spans spans);
    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        SpanWeight matchWeight = match.CreateWeight(searcher, scoreMode, boost);
        return new SpanPositionCheckWeight(this, matchWeight, searcher, scoreMode.NeedsScores() ? GetTermStates(matchWeight) : null, boost);
    }

    /// <summary>
    /// Creates SpanPositionCheckQuery scorer instances
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public class SpanPositionCheckWeight : SpanWeight
    {
        internal readonly SpanWeight matchWeight;
        public SpanPositionCheckWeight(SpanPositionCheckQuery pclass, SpanWeight matchWeight, IndexSearcher searcher, IDictionary<Term, TermStates> terms, float boost) : base(pclass, searcher, terms, boost)
        {
            this.pclass = pclass;
            this.matchWeight = matchWeight;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return matchWeight.IsCacheable(ctx);
        }

        public override void ExtractTermStates(IDictionary<Term, TermStates> contexts)
        {
            matchWeight.ExtractTermStates(contexts);
        }

        public override Spans GetSpans(LeafReaderContext context, Postings requiredPostings)
        {
            Spans matchSpans = matchWeight.GetSpans(context, requiredPostings);
            return (matchSpans == null) ? null : new AnonymousFilterSpans(matchSpans, this);
        }

        private sealed class AnonymousFilterSpans : FilterSpans
        {
            protected override AcceptStatus Accept(Spans candidate)
            {
                return this.pclass.pclass.AcceptPosition(candidate);
            }

            private readonly Lucene.Queries.Spans.Spans matchSpans;
            private readonly SpanPositionCheckWeight pclass;
            public AnonymousFilterSpans(Lucene.Queries.Spans.Spans matchSpans, SpanPositionCheckWeight pclass) : base(matchSpans)
            {
                this.matchSpans = matchSpans;
                this.pclass = pclass;
            }
        }

        private readonly SpanPositionCheckQuery pclass;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        SpanQuery rewritten = (SpanQuery)(match.Rewrite(indexSearcher));
        if (rewritten != match)
        {
            try
            {
                SpanPositionCheckQuery clone = (SpanPositionCheckQuery)(this.Clone());
                clone.match = rewritten;
                return clone;
            }
            catch (CloneNotSupportedException e)
            {
                throw new InvalidOperationException(nameof(CloneNotSupportedException), e);
            }
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(GetField()))
        {
            match.Visit(visitor.GetSubVisitor(BooleanClause.Occur.MUST, this));
        }
    }

    /// <summary>
    /// Returns true iff <code>other</code> is equal to this.
    /// </summary>
    public override bool Equals(object other)
    {
        return SameClassAs(other) && match.Equals(((SpanPositionCheckQuery)(other)).match);
    }

    public override int GetHashCode()
    {
        return ClassHash() ^ match.GetHashCode();
    }

    public object Clone()
    {
        return this.MemberwiseClone();
    }
}