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
using static Lucene.Queries.Spans.FilterSpans.AcceptStatus;

namespace Lucene.Queries.Spans;
public abstract class FilterSpans : Spans
{
    /// <summary>
    /// The wrapped spans instance.
    /// </summary>
    protected readonly Spans @in;
    private bool atFirstInCurrentDoc = false;
    private int startPos = -1;
    /// <summary>
    /// Wrap the given {@link Spans}.
    /// </summary>
    protected FilterSpans(Spans @in)
    {
        this.@in = Objects.RequireNonNull(@in);
    }

    /// <summary>
    /// Returns YES if the candidate should be an accepted match, NO if it should not, and
    /// NO_MORE_IN_CURRENT_DOC if iteration should move on to the next document.
    /// </summary>
    protected abstract AcceptStatus Accept(Spans candidate);
    public override int NextDoc()
    {
        while (true)
        {
            int doc = @in.NextDoc();
            if (doc == NO_MORE_DOCS)
            {
                return NO_MORE_DOCS;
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
        while (doc != NO_MORE_DOCS)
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

        for (;;)
        {
            startPos = @in.NextStartPosition();
            if (startPos == NO_MORE_POSITIONS)
            {
                return NO_MORE_POSITIONS;
            }

            switch (Accept(@in))
            {
                case YES:
                    return startPos;
                case NO:
                    break;
                case NO_MORE_IN_CURRENT_DOC:
                    // startPos ahead for the current doc.
                    return startPos = NO_MORE_POSITIONS;
            }
        }
    }

    public override int StartPosition()
    {
        return atFirstInCurrentDoc ? -1 : startPos;
    }

    public override int EndPosition()
    {
        return atFirstInCurrentDoc ? -1 : (startPos != NO_MORE_POSITIONS) ? @in.EndPosition() : NO_MORE_POSITIONS;
    }

    public override int Width()
    {
        return @in.Width();
    }

    public override void Collect(SpanCollector collector)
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

        private readonly Lucene.Search.DocIdSetIterator approximation;
        private readonly FilterSpans pclass;
        private readonly TwoPhaseIterator inner;
        public AnonymousTwoPhaseIterator(Lucene.Search.DocIdSetIterator approximation, FilterSpans pclass, TwoPhaseIterator inner) : base(approximation)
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

        private readonly Lucene.Search.DocIdSetIterator @in;
        private readonly FilterSpans pclass;
        public AnonymousTwoPhaseIterator1(Lucene.Search.DocIdSetIterator @in, FilterSpans pclass) : base(@in)
        {
            this.@in = @in;
            this.pclass = pclass;
        }
    }

    public override float PositionsCost()
    {
        // asTwoPhaseIterator never returns null
        throw new NotSupportedException();
    }

    /// <summary>
    /// Returns true if the current document matches.
    /// 
    /// <p>This is called during two-phase processing.
    /// </summary>
     // return true if the current document matches
    private bool TwoPhaseCurrentDocMatches()
    {
        atFirstInCurrentDoc = false;
        startPos = @in.NextStartPosition();
        if (Asserts.Enabled && !(startPos != NO_MORE_POSITIONS))
            throw new InvalidOperationException("startPos!=NO_MORE_POSITIONS");
        for (;;)
        {
            switch (Accept(@in))
            {
                case YES:
                    atFirstInCurrentDoc = true;
                    return true;
                case NO:
                    startPos = @in.NextStartPosition();
                    if (startPos != NO_MORE_POSITIONS)
                    {
                        break;
                    }
                    goto case NO_MORE_IN_CURRENT_DOC;
                case NO_MORE_IN_CURRENT_DOC:
                        startPos = -1;
                        return false;
                    }
        }
    }

    /// <summary>
    /// Status returned from {@link FilterSpans#accept(Spans)} that indicates whether a candidate match
    /// should be accepted, rejected, or rejected and move on to the next document.
    /// </summary>
    public enum AcceptStatus
    {
        /// <summary>
        /// Indicates the match should be accepted
        /// </summary>
        YES,
        /// <summary>
        /// Indicates the match should be rejected
        /// </summary>
        NO,
        /// <summary>
        /// Indicates the match should be rejected, and the enumeration may continue with the next
        /// document.
        /// </summary>
        NO_MORE_IN_CURRENT_DOC
    }
}