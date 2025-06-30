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
public class NearSpansUnordered : ConjunctionSpans
{
    private readonly int allowedSlop;
    private SpanTotalLengthEndPositionWindow spanWindow;
    public NearSpansUnordered(int allowedSlop, IList<Spans> subSpans) : base(subSpans)
    {
        this.allowedSlop = allowedSlop;
        this.spanWindow = new SpanTotalLengthEndPositionWindow();
    }

    /// <summary>
    /// Maintain totalSpanLength and maxEndPosition
    /// </summary>
    private class SpanTotalLengthEndPositionWindow : PriorityQueue<Spans>
    {
        internal int totalSpanLength;
        internal int maxEndPosition;
        public SpanTotalLengthEndPositionWindow() : base(this.pclass.subSpans.length)
        {
        }

        protected override bool LessThan(Spans spans1, Spans spans2)
        {
            return PositionsOrdered(spans1, spans2);
        }

        internal virtual void StartDocument()
        {
            Clear();
            totalSpanLength = 0;
            maxEndPosition = -1;
            foreach (Spans spans in this.pclass.subSpans)
            {
                if (!(spans.StartPosition() == -1))
                    Debug.Fail("spans.StartPosition()==-1");
                spans.NextStartPosition();
                if (!(spans.StartPosition() != NO_MORE_POSITIONS))
                    Debug.Fail("spans.StartPosition()!=NO_MORE_POSITIONS");
                Add(spans);
                if (spans.EndPosition() > maxEndPosition)
                {
                    maxEndPosition = spans.EndPosition();
                }

                int spanLength = spans.EndPosition() - spans.StartPosition();
                if (!(spanLength >= 0))
                    Debug.Fail("spanLength>=0");
                totalSpanLength += spanLength;
            }
        }

        internal virtual bool NextPosition()
        {
            Spans topSpans = Top();
            if (!(topSpans.StartPosition() != NO_MORE_POSITIONS))
                Debug.Fail("topSpans.StartPosition()!=NO_MORE_POSITIONS");
            int spanLength = topSpans.EndPosition() - topSpans.StartPosition();
            int nextStartPos = topSpans.NextStartPosition();
            if (nextStartPos == NO_MORE_POSITIONS)
            {
                return false;
            }

            totalSpanLength -= spanLength;
            spanLength = topSpans.EndPosition() - topSpans.StartPosition();
            totalSpanLength += spanLength;
            if (topSpans.EndPosition() > maxEndPosition)
            {
                maxEndPosition = topSpans.EndPosition();
            }

            UpdateTop();
            return true;
        }

        internal virtual bool AtMatch()
        {
            bool res = (maxEndPosition - Top().StartPosition() - totalSpanLength) <= this.pclass.allowedSlop;
            return res;
        }

        private readonly NearSpansUnordered pclass;
    }

    /// <summary>
    /// Check whether two Spans in the same document are ordered with possible overlap.
    /// </summary>
    /// <returns>true iff spans1 starts before spans2 or the spans start at the same position, and
    ///     spans1 ends before spans2.</returns>
    internal static bool PositionsOrdered(Spans spans1, Spans spans2)
    {
        if (!(spans1.DocID() == spans2.DocID()))
            Debug.Fail("doc1 " + spans1.DocID() + " != doc2 " + spans2.DocID());
        int start1 = spans1.StartPosition();
        int start2 = spans2.StartPosition();
        return (start1 == start2) ? (spans1.EndPosition() < spans2.EndPosition()) : (start1 < start2);
    }

    internal override bool TwoPhaseCurrentDocMatches()
    {
        // at doc with all subSpans
        spanWindow.StartDocument();
        while (true)
        {
            if (spanWindow.AtMatch())
            {
                atFirstInCurrentDoc = true;
                oneExhaustedInCurrentDoc = false;
                return true;
            }

            if (!spanWindow.NextPosition())
            {
                return false;
            }
        }
    }

    public override int NextStartPosition()
    {
        if (atFirstInCurrentDoc)
        {
            atFirstInCurrentDoc = false;
            return spanWindow.Top().StartPosition();
        }

        if (!(spanWindow.Top().StartPosition() != -1))
            Debug.Fail("spanWindow.Top().StartPosition()!=-1");
        if (!(spanWindow.Top().StartPosition() != NO_MORE_POSITIONS))
            Debug.Fail("spanWindow.Top().StartPosition()!=NO_MORE_POSITIONS");
        while (true)
        {
            if (!spanWindow.NextPosition())
            {
                oneExhaustedInCurrentDoc = true;
                return NO_MORE_POSITIONS;
            }

            if (spanWindow.AtMatch())
            {
                return spanWindow.Top().StartPosition();
            }
        }
    }

    public override int StartPosition()
    {
        if (!(spanWindow.Top() != null))
            Debug.Fail("spanWindow.Top()!=null");
        return atFirstInCurrentDoc ? -1 : oneExhaustedInCurrentDoc ? NO_MORE_POSITIONS : spanWindow.Top().StartPosition();
    }

    public override int EndPosition()
    {
        return atFirstInCurrentDoc ? -1 : oneExhaustedInCurrentDoc ? NO_MORE_POSITIONS : spanWindow.maxEndPosition;
    }

    public override int Width()
    {
        return spanWindow.maxEndPosition - spanWindow.Top().StartPosition();
    }

    public override void Collect(SpanCollector collector)
    {
        foreach (Spans spans in subSpans)
        {
            spans.Collect(collector);
        }
    }
}