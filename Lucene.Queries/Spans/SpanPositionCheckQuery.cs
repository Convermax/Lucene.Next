using Lucene.Index;
using Lucene.Search;
using static Lucene.Queries.Spans.FilterSpans;

namespace Lucene.Queries.Spans;

/// <summary>
/// Base class for filtering a SpanQuery based on the position of a match.
/// </summary>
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
    /// <para>
    /// Implementing classes are required to return whether the current position is a match for the
    /// passed in "match" <see cref="SpanQuery"/>.
    /// </para>
    /// <para>
    /// This is only called if the underlying last <see cref="Spans.NextStartPosition()"/> for the match
    /// indicated a valid start position.
    /// </para>
    /// </summary>
    /// <param name="spans">The <see cref="Spans"/> instance, positioned at the spot to check</param>
    /// <returns>whether the match is accepted, rejected, or rejected and should move to the next doc.</returns>
    /// <remarks>See <c>Spans.NextDoc()</c></remarks>
    protected abstract AcceptStatus AcceptPosition(Spans spans);
    public override SpanWeight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        SpanWeight matchWeight = match.CreateWeight(searcher, scoreMode, boost);
        return new SpanPositionCheckWeight(this, matchWeight, searcher, scoreMode.NeedsScores() ? GetTermStates(matchWeight) : null, boost);
    }

    /// <summary>
    /// Creates SpanPositionCheckQuery scorer instances
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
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

            private readonly SpanPositionCheckWeight pclass;
            public AnonymousFilterSpans(Spans matchSpans, SpanPositionCheckWeight pclass) : base(matchSpans)
            {
                this.pclass = pclass;
            }
        }

        private readonly SpanPositionCheckQuery pclass;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        SpanQuery rewritten = (SpanQuery)match.Rewrite(indexSearcher);
        if (rewritten != match)
        {
            try
            {
                SpanPositionCheckQuery clone = (SpanPositionCheckQuery)this.Clone();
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
    /// Returns true iff <c>other</c> is equal to this.
    /// </summary>
    public override bool Equals(Query other)
    {
        return SameClassAs(other) && match.Equals(((SpanPositionCheckQuery)other).match);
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
