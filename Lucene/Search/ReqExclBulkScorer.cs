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
    private readonly WindowBits windowBits;

    internal ReqExclBulkScorer(BulkScorer req, Scorer excl, int maxDoc) : this(req, excl.TwoPhaseIterator(), excl, maxDoc)
    {
    }

    internal ReqExclBulkScorer(BulkScorer req, DocIdSetIterator excl, int maxDoc) : this(req, null, excl, maxDoc)
    {
    }

    internal ReqExclBulkScorer(BulkScorer req, TwoPhaseIterator excl, int maxDoc) : this(req, excl, excl.Approximation(), maxDoc)
    {
    }

    private ReqExclBulkScorer(BulkScorer req, TwoPhaseIterator twoPhaseExcl, Scorer fallbackExcl, int maxDoc) : this(req, twoPhaseExcl, twoPhaseExcl != null ? twoPhaseExcl.Approximation() : fallbackExcl.GetEnumerator(), maxDoc)
    {
    }

    private ReqExclBulkScorer(BulkScorer req, TwoPhaseIterator excl, DocIdSetIterator approximation, int maxDoc)
    {
        this.req = req;
        this.exclTwoPhase = excl;
        this.exclApproximation = approximation;
        this.windowBits = ShouldUseWindow(req, excl, maxDoc) ? new WindowBits() : null;
    }

    private static bool ShouldUseWindow(BulkScorer req, TwoPhaseIterator excl, int maxDoc)
    {
        if (excl == null)
        {
            return true;
        }

        return ShouldUseWindow(req.Cost(), excl.Approximation().Cost(), excl.MatchCost(), maxDoc);
    }

    internal static bool ShouldUseWindow(long reqCost, long exclApproxCost, float matchCost, int maxDoc)
    {
        double reqFraction = (double)Math.Min(maxDoc, reqCost) / maxDoc;
        double exclFraction = (double)Math.Min(maxDoc, exclApproxCost) / maxDoc;

        double windowCost = exclFraction * (ReqExclScorer.ADVANCE_COST + matchCost * (1 - reqFraction));
        double switches = 2 * exclFraction * reqFraction / (exclFraction + reqFraction);
        double leapFrogCost = switches * 2 * ReqExclScorer.ADVANCE_COST;
        return (windowCost / 128) < leapFrogCost;
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        int upTo = windowBits == null ? ScoreLeapFrog(collector, acceptDocs, min, max) : ScoreWindowed(collector, acceptDocs, min, max);
        if (upTo == max)
        {
            upTo = req.Score(collector, acceptDocs, max, max);
        }

        return upTo;
    }

    private int ScoreLeapFrog(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        int upTo = min;
        int exclDoc = exclApproximation.DocID();

        while (upTo < max)
        {
            if (exclDoc < upTo)
            {
                exclDoc = exclApproximation.Advance(upTo);
            }

            if (exclDoc == upTo)
            {
                if (exclTwoPhase.Matches())
                {
                    // upTo is excluded (matches() just confirmed it), so skip the whole run of consecutive
                    // excluded docs at once. The default TwoPhaseIterator#docIDRunEnd() conservatively
                    // returns the current doc, so clamp to at least upTo+1 to guarantee progress when the
                    // run end is not overridden.
                    upTo = Math.Max(upTo + 1, Math.Min(exclTwoPhase.DocIDRunEnd(), max));
                }

                exclDoc = exclApproximation.NextDoc();
            }
            else
            {
                upTo = req.Score(collector, acceptDocs, upTo, Math.Min(exclDoc, max));
            }
        }

        return upTo;
    }

    private int ScoreWindowed(LeafCollector collector, Bits acceptDocs, int min, int max)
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
            if (Asserts.Enabled && !(index >= windowBase && index < windowEnd))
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