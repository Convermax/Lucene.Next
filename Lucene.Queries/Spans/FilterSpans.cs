using Lucene.Search;

namespace Lucene.Queries.Spans;

/// <summary>
/// A <see cref="Spans"/> implementation wrapping another spans instance, allowing to filter spans matches
/// easily by implementing <c>Accept</c>
/// </summary>
public abstract class FilterSpans : Spans
{
    /// <summary>
    /// The wrapped spans instance.
    /// </summary>
    protected readonly Spans @in;
    private bool atFirstInCurrentDoc = false;
    private int startPos = -1;
    /// <summary>
    /// Wrap the given <see cref="Spans"/>.
    /// </summary>
    protected FilterSpans(Spans @in)
    {
        this.@in = Objects.RequireNonNull(@in);
    }

    /// <summary>
    /// Returns YES if the candidate should be an accepted match, NO if it should not, and
    /// NoMoreInCurrentDoc if iteration should move on to the next document.
    /// </summary>
    protected abstract AcceptStatus Accept(Spans candidate);
    public override int NextDoc()
    {
        while (true)
        {
            int doc = @in.NextDoc();
            if (doc == NoMoreDocs)
            {
                return NoMoreDocs;
            }
            else if (TwoPhaseCurrentDocMatches())
            {
                return doc;
            }
        }
    }

    public override int Advance(int target)
    {
        int doc = @in.Advance(target);
        while (doc != NoMoreDocs)
        {
            if (TwoPhaseCurrentDocMatches())
            {
                break;
            }

            doc = @in.NextDoc();
        }

        return doc;
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override int NextStartPosition()
    {
        if (atFirstInCurrentDoc)
        {
            atFirstInCurrentDoc = false;
            return startPos;
        }

        for (; ; )
        {
            startPos = @in.NextStartPosition();
            if (startPos == NoMorePositions)
            {
                return NoMorePositions;
            }

            switch (Accept(@in))
            {
                case AcceptStatus.Yes:
                    return startPos;
                case AcceptStatus.No:
                    break;
                case AcceptStatus.NoMoreInCurrentDoc:
                    // startPos ahead for the current doc.
                    return startPos = NoMorePositions;
            }
        }
    }

    public override int StartPosition()
    {
        return atFirstInCurrentDoc ? -1 : startPos;
    }

    public override int EndPosition()
    {
        return atFirstInCurrentDoc ? -1 : (startPos != NoMorePositions) ? @in.EndPosition() : NoMorePositions;
    }

    public override int Width()
    {
        return @in.Width();
    }

    public override void Collect(ISpanCollector collector)
    {
        @in.Collect(collector);
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override string ToString()
    {
        return "Filter(" + @in.ToString() + ")";
    }

    public override TwoPhaseIterator AsTwoPhaseIterator()
    {
        TwoPhaseIterator inner = @in.AsTwoPhaseIterator();
        if (inner != null)
        {
            // wrapped instance has an approximation
            return new AnonymousTwoPhaseIterator(inner.Approximation(), this, inner);
        }
        else
        {
            // wrapped instance has no approximation, but
            // we can still defer matching until absolutely needed.
            return new AnonymousTwoPhaseIterator1(@in, this);
        }
    }

    private sealed class AnonymousTwoPhaseIterator : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return inner.Matches() && this.pclass.TwoPhaseCurrentDocMatches();
        }

        public override float MatchCost()
        {
            // underestimate
            return inner.MatchCost();
        }

        public override string ToString()
        {
            return "FilterSpans@asTwoPhaseIterator(inner=" + inner + ", in=" + this.pclass.@in + ")";
        }

        private readonly FilterSpans pclass;
        private readonly TwoPhaseIterator inner;
        public AnonymousTwoPhaseIterator(DocIdSetIterator approximation, FilterSpans pclass, TwoPhaseIterator inner) : base(approximation)
        {
            this.pclass = pclass;
            this.inner = inner;
        }
    }

    private sealed class AnonymousTwoPhaseIterator1 : TwoPhaseIterator
    {
        public override bool Matches()
        {
            return this.pclass.TwoPhaseCurrentDocMatches();
        }

        public override float MatchCost()
        {
            // overestimate
            return this.pclass.@in.PositionsCost();
        }

        public override string ToString()
        {
            return "FilterSpans@asTwoPhaseIterator(in=" + this.pclass.@in + ")";
        }

        private readonly FilterSpans pclass;
        public AnonymousTwoPhaseIterator1(DocIdSetIterator @in, FilterSpans pclass) : base(@in)
        {
            this.pclass = pclass;
        }
    }

    public override float PositionsCost()
    {
        // asTwoPhaseIterator never returns null
        throw new NotSupportedException();
    }

    // return true if the current document matches
    /// <summary>
    /// <para>
    /// Returns true if the current document matches.
    /// </para>
    /// <para>
    /// This is called during two-phase processing.
    /// </para>
    /// </summary>
    private bool TwoPhaseCurrentDocMatches()
    {
        atFirstInCurrentDoc = false;
        startPos = @in.NextStartPosition();
        if (Asserts.Enabled && !(startPos != NoMorePositions))
            throw new InvalidOperationException("startPos!=NO_MORE_POSITIONS");
        for (; ; )
        {
            switch (Accept(@in))
            {
                case AcceptStatus.Yes:
                    atFirstInCurrentDoc = true;
                    return true;
                case AcceptStatus.No:
                    startPos = @in.NextStartPosition();
                    if (startPos != NoMorePositions)
                    {
                        break;
                    }
                    goto case AcceptStatus.NoMoreInCurrentDoc;
                case AcceptStatus.NoMoreInCurrentDoc:
                    startPos = -1;
                    return false;
            }
        }
    }

    /// <summary>
    /// Status returned from <see cref="FilterSpans.Accept(Spans)"/> that indicates whether a candidate match
    /// should be accepted, rejected, or rejected and move on to the next document.
    /// </summary>
    public enum AcceptStatus
    {
        /// <summary>
        /// Indicates the match should be accepted
        /// </summary>
        Yes,
        /// <summary>
        /// Indicates the match should be rejected
        /// </summary>
        No,
        /// <summary>
        /// Indicates the match should be rejected, and the enumeration may continue with the next
        /// document.
        /// </summary>
        NoMoreInCurrentDoc
    }
}
