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

namespace Lucene.Search;
internal sealed class ReqExclBulkScorer : BulkScorer
{
    private static readonly int WINDOW_SIZE = 4096;
    private readonly BulkScorer req;
    private readonly DocIdSetIterator exclApproximation;
    private readonly TwoPhaseIterator exclTwoPhase;
    private readonly WindowBits windowBits = new WindowBits();

    internal ReqExclBulkScorer(BulkScorer req, Scorer excl)
    {
        this.req = req;
        this.exclTwoPhase = excl.TwoPhaseIterator();
        if (exclTwoPhase != null)
        {
            this.exclApproximation = exclTwoPhase.approximation;
        }
        else
        {
            this.exclApproximation = excl.GetEnumerator();
        }
    }

    internal ReqExclBulkScorer(BulkScorer req, DocIdSetIterator excl)
    {
        this.req = req;
        this.exclTwoPhase = null;
        this.exclApproximation = excl;
    }

    internal ReqExclBulkScorer(BulkScorer req, TwoPhaseIterator excl)
    {
        this.req = req;
        this.exclTwoPhase = excl;
        this.exclApproximation = excl.approximation;
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        FixedBitSet windowMask = windowBits.windowMask;

        int upTo = min;
        while (upTo < max)
        {
            int windowMin = upTo;
            int windowMax = (int)Math.Min((long)max, (long)windowMin + WINDOW_SIZE);

            if (exclApproximation.DocID() < windowMin)
            {
                exclApproximation.Advance(windowMin);
            }

            windowMask.Clear();

            if (exclTwoPhase == null)
            {
                exclApproximation.IntoBitSet(windowMax, windowMask, windowMin);
            }
            else
            {
                exclTwoPhase.IntoBitSet(windowMax, windowMask, windowMin);
            }

            int windowLength = windowMax - windowMin;
            int validWindowLength = acceptDocs == null ? windowLength : Math.Max(0, Math.Min(windowLength, acceptDocs.Length() - windowMin));
            windowMask.Flip(0, validWindowLength);
            if (validWindowLength < windowLength)
            {
                windowMask.Clear(validWindowLength, windowLength);
            }

            if (acceptDocs != null)
            {
                acceptDocs.ApplyMask(windowMask, windowMin);
            }

            windowBits.Reset(windowMin, windowMax, acceptDocs == null ? max : acceptDocs.Length());
            upTo = req.Score(collector, windowBits, windowMin, windowMax);
        }

        if (upTo == max)
        {
            upTo = req.Score(collector, acceptDocs, max, max);
        }

        return upTo;
    }

    public override long Cost()
    {
        return req.Cost();
    }

    internal sealed class WindowBits : Bits
    {
        internal readonly FixedBitSet windowMask = new FixedBitSet(WINDOW_SIZE);
        private int windowBase;
        private int windowEnd;
        private int length;

        internal void Reset(int windowBase, int windowEnd, int length)
        {
            this.windowBase = windowBase;
            this.windowEnd = windowEnd;
            this.length = length;
        }

        public bool Get(int index)
        {
            if (!(index >= windowBase && index < windowEnd))
                throw new InvalidOperationException("index>=windowBase&&index<windowEnd");
            return windowMask.Get(index - windowBase);
        }

        public int Length()
        {
            return length;
        }

        public void ApplyMask(FixedBitSet bitSet, int offset)
        {
            int bitSetEnd = Math.Min(DocIdSetIterator.NO_MORE_DOCS, offset + bitSet.Length());
            // The absolute doc ID ranges for bitSet and the current window.
            int from = Math.Max(windowBase, offset);
            int to = Math.Min(windowEnd, bitSetEnd);
            if (from >= to)
            {
                bitSet.Clear();
                return;
            }

            int targetFrom = from - offset;
            if (targetFrom > 0)
            {
                bitSet.Clear(0, targetFrom);
            }

            int targetTo = to - offset;
            if (targetTo < bitSet.Length())
            {
                bitSet.Clear(targetTo, bitSet.Length());
            }

            FixedBitSet.AndRange(windowMask, from - windowBase, bitSet, targetFrom, to - from);
        }
    }
}