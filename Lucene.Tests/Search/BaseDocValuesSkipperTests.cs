using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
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
public abstract class BaseDocValuesSkipperTests : LuceneTestCase
{
    // Dense up to 1024+64=1088, sparse (even docs only) from 1088 onward.
    // This means block [1024,1087] is dense YES while [1088,1151] is sparse YES_IF_PRESENT,
    // both in the same level-1 block [1024,1151] — exercising the docIDRunEnd density check.
    internal static readonly int DENSE_END = 1088;
    /// <summary>
    /// Number of docs in the fake segment; docs at or beyond this bound do not exist.
    /// </summary>
    internal static readonly int MAX_DOC = 2048;
    /// <summary>
    /// Single definition of the fake field's data shape: the first doc that has a value and is greater
    /// than or equal to {@code target}, or {@link DocIdSetIterator#NO_MORE_DOCS}. Pure function, does
    /// not touch iteration state.
    /// </summary>
    private static int FirstDocWithValueOnOrAfter(int target)
    {
        if (target >= MAX_DOC)
        {
            return DocIdSetIterator.NO_MORE_DOCS;
        }
        else if (target < DENSE_END)
        {
            return target;
        }
        else
        {
            // sparse: round up to even
            int d = target + (target & 1);
            return d >= MAX_DOC ? DocIdSetIterator.NO_MORE_DOCS : d;
        }
    }

    /// <summary>
    /// Fake numeric doc values: value pattern repeats every 1024 docs (d%1024 in [0,128) matches,
    /// [128,256) is above queryMax, [256,512) is below queryMin, [512,1024) is a mix). Docs 0 through
    /// {@link #DENSE_END}-1 are dense (all have values); docs from {@link #DENSE_END} onward are
    /// sparse (only even docs have a value).
    /// 
    /// <p>The returned instance is wrapped in {@link AssertingNumericDocValues}, which enforces the
    /// forward-only iteration contracts like real sparse implementations rely on.
    /// </summary>
    protected static NumericDocValues DocValues(long queryMin, long queryMax)
    {
        NumericDocValues values = new AnonymousNumericDocValues(queryMin, queryMax);
        return new AssertingNumericDocValues(values, MAX_DOC);
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        internal int doc = -1;
        public override bool AdvanceExact(int target)
        {
            // Per the advanceExact contract, position on target whether or not it has a value
            // (the asserting wrapper checks this).
            doc = target;
            return FirstDocWithValueOnOrAfter(target) == target;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            return doc = FirstDocWithValueOnOrAfter(target);
        }

        public override long LongValue()
        {
            int d = doc % 1024;
            if (d < 128)
            {
                return (queryMin + queryMax) >> 1;
            }
            else if (d < 256)
            {
                return queryMax + 1;
            }
            else if (d < 512)
            {
                return queryMin - 1;
            }
            else
            {
                return ((d / 2) % 3) switch
                {
                    0 => queryMin - 1,
                    1 => queryMax + 1,
                    2 => (queryMin + queryMax) >> 1,
                    _ => throw new InvalidOperationException()};
            }
        }

        public override long Cost()
        {
            return 42;
        }

        private readonly long queryMin;
        private readonly long queryMax;
        public AnonymousNumericDocValues(long queryMin, long queryMax)
        {
            this.queryMin = queryMin;
            this.queryMax = queryMax;
        }
    }

    /// <summary>
    /// Fake skipper over a NumericDocValues field built by an equivalent call to {@link
    /// #docValues(long, long)}. Dense up to doc {@link #DENSE_END}, sparse (even docs only) after
    /// that. This means block [1024,1087] is dense YES while [1088,1151] is sparse YES_IF_PRESENT,
    /// both in the same level-1 block — exercising the docIDRunEnd density check.
    /// </summary>
    protected static DocValuesSkipper DocValuesSkipper(long queryMin, long queryMax, bool doLevels)
    {
        return new AnonymousDocValuesSkipper(doLevels, queryMin, queryMax);
    }

    private sealed class AnonymousDocValuesSkipper : DocValuesSkipper
    {
        internal int doc = -1;
        public override void Advance(int target)
        {
            doc = target;
        }

        public override int NumLevels()
        {
            return doLevels ? 3 : 1;
        }

        public override int MinDocID(int level)
        {
            int rangeLog = 9 - NumLevels() + level;
            // the level is the log2 of the interval
            if (doc < 0)
            {
                return -1;
            }
            else if (doc >= MAX_DOC)
            {
                return DocIdSetIterator.NO_MORE_DOCS;
            }
            else
            {
                int mask = (1 << rangeLog) - 1;
                // prior multiple of 2^level
                return doc & ~mask;
            }
        }

        public override int MaxDocID(int level)
        {
            int rangeLog = 9 - NumLevels() + level;
            int minDocID = MinDocID(level);
            return minDocID switch
            {
                -1 => -1,
                DocIdSetIterator.NO_MORE_DOCS => DocIdSetIterator.NO_MORE_DOCS,
                _ => minDocID + (1 << rangeLog) - 1
            };
        }

        public override long MinValue(int level)
        {
            int dStart = MinDocID(level) % 1024;
            int dEnd = MaxDocID(level) % 1024;
            long min = long.MaxValue;
            if (dStart <= 127 && dEnd >= 0)
                min = Math.Min(min, queryMin);
            if (dStart <= 255 && dEnd >= 128)
                min = Math.Min(min, queryMax + 1);
            if (dStart <= 511 && dEnd >= 256)
                min = Math.Min(min, queryMin - 1);
            if (dEnd >= 512)
                min = Math.Min(min, queryMin - 1);
            return min;
        }

        public override long MaxValue(int level)
        {
            int dStart = MinDocID(level) % 1024;
            int dEnd = MaxDocID(level) % 1024;
            long max = long.MinValue;
            if (dStart <= 127 && dEnd >= 0)
                max = Math.Max(max, queryMax);
            if (dStart <= 255 && dEnd >= 128)
                max = Math.Max(max, queryMax + 1);
            if (dStart <= 511 && dEnd >= 256)
                max = Math.Max(max, queryMin - 1);
            if (dEnd >= 512)
                max = Math.Max(max, queryMax + 1);
            return max;
        }

        public override int DocCount(int level)
        {
            int rangeLog = 9 - NumLevels() + level;
            int blockSize = 1 << rangeLog;
            int minDoc = MinDocID(level);
            if (minDoc < 0 || minDoc >= MAX_DOC)
            {
                return 0;
            }

            if (minDoc >= DENSE_END)
            {
                return blockSize / 2;
            }

            // Block starts in dense region — count dense + sparse portions
            int denseCount = Math.Min(blockSize, DENSE_END - minDoc);
            int sparseCount = (blockSize - denseCount) / 2;
            return denseCount + sparseCount;
        }

        public override long MinValue()
        {
            return long.MinValue;
        }

        public override long MaxValue()
        {
            return long.MaxValue;
        }

        public override int DocCount()
        {
            // 1088 + 480 = 1568
            return DENSE_END + (MAX_DOC - DENSE_END) / 2;
        }

        public override int MaxValueCount()
        {
            return 1;
        }

        private readonly bool doLevels;
        private readonly long queryMin;
        private readonly long queryMax;
        public AnonymousDocValuesSkipper(bool doLevels, long queryMin, long queryMax)
        {
            this.doLevels = doLevels;
            this.queryMin = queryMin;
            this.queryMax = queryMax;
        }
    }
}