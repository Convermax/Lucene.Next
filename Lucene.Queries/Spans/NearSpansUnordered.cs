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
    private readonly PriorityQueue<Spans> spanWindow;
    private int totalSpanLength;
    private int maxEndPosition;
    public NearSpansUnordered(int allowedSlop, IList<Spans> subSpans) : base(subSpans)
    {
        this.allowedSlop = allowedSlop;
        this.spanWindow = PriorityQueue.UsingComparator(base.subSpans.Length, Comparator.ComparingInt<Spans>(spans => spans.StartPosition()).ThenComparingInt(spans => spans.EndPosition()));
    }

    private void StartDocument()
    {
        spanWindow.Clear();
        totalSpanLength = 0;
        maxEndPosition = -1;
        foreach (Spans spans in subSpans)
        {
            if (Asserts.Enabled && !(spans.StartPosition() == -1))
                throw new InvalidOperationException("spans.StartPosition()==-1");
            spans.NextStartPosition();
            if (Asserts.Enabled && !(spans.StartPosition() != NO_MORE_POSITIONS))
                throw new InvalidOperationException("spans.StartPosition()!=NO_MORE_POSITIONS");
            spanWindow.Add(spans);
            if (spans.EndPosition() > maxEndPosition)
            {
                maxEndPosition = spans.EndPosition();
            }

            int spanLength = spans.EndPosition() - spans.StartPosition();
            if (Asserts.Enabled && !(spanLength >= 0))
                throw new InvalidOperationException("spanLength>=0");
            totalSpanLength += spanLength;
        }
    }

    private bool NextPosition()
    {
        Spans topSpans = spanWindow.Top();
        if (Asserts.Enabled && !(topSpans.StartPosition() != NO_MORE_POSITIONS))
            throw new InvalidOperationException("topSpans.StartPosition()!=NO_MORE_POSITIONS");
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

        spanWindow.UpdateTop();
        return true;
    }

    private bool AtMatch()
    {
        return (maxEndPosition - spanWindow.Top().StartPosition() - totalSpanLength) <= allowedSlop;
    }

    internal override bool TwoPhaseCurrentDocMatches()
    {
        // at doc with all subSpans
        StartDocument();
        while (true)
        {
            if (AtMatch())
            {
                atFirstInCurrentDoc = true;
                oneExhaustedInCurrentDoc = false;
                return true;
            }

            if (!NextPosition())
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

        if (Asserts.Enabled && !(spanWindow.Top().StartPosition() != -1))
            throw new InvalidOperationException("spanWindow.Top().StartPosition()!=-1");
        if (Asserts.Enabled && !(spanWindow.Top().StartPosition() != NO_MORE_POSITIONS))
            throw new InvalidOperationException("spanWindow.Top().StartPosition()!=NO_MORE_POSITIONS");
        while (true)
        {
            if (!NextPosition())
            {
                oneExhaustedInCurrentDoc = true;
                return NO_MORE_POSITIONS;
            }

            if (AtMatch())
            {
                return spanWindow.Top().StartPosition();
            }
        }
    }

    public override int StartPosition()
    {
        if (Asserts.Enabled && !(spanWindow.Top() != null))
            throw new InvalidOperationException("spanWindow.Top()!=null");
        return atFirstInCurrentDoc ? -1 : oneExhaustedInCurrentDoc ? NO_MORE_POSITIONS : spanWindow.Top().StartPosition();
    }

    public override int EndPosition()
    {
        return atFirstInCurrentDoc ? -1 : oneExhaustedInCurrentDoc ? NO_MORE_POSITIONS : maxEndPosition;
    }

    public override int Width()
    {
        return maxEndPosition - spanWindow.Top().StartPosition();
    }

    public override void Collect(SpanCollector collector)
    {
        foreach (Spans spans in subSpans)
        {
            spans.Collect(collector);
        }
    }
}