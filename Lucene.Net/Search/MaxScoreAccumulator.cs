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

namespace Org.Apache.Lucene.Search;
internal sealed class MaxScoreAccumulator
{
    // we use 2^10-1 to check the remainder with a bitwise operation
    internal static readonly int DEFAULT_INTERVAL = 0x3ff;
    // scores are always positive
    internal readonly LongAccumulator acc = new LongAccumulator(MaxScoreAccumulator.MaxEncode(), long.MinValue);
    // non-final and visible for tests
    internal long modInterval;
    internal MaxScoreAccumulator()
    {
        this.modInterval = DEFAULT_INTERVAL;
    }

    /// <summary>
    /// Return the max encoded DocAndScore in a way that is consistent with {@link
    /// DocAndScore#compareTo}.
    /// </summary>
    private static long MaxEncode(long v1, long v2)
    {
        float score1 = Float.IntBitsToFloat((int)((v1 >> 32)));
        float score2 = Float.IntBitsToFloat((int)((v2 >> 32)));
        int cmp = Float.Compare(score1, score2);
        if (cmp == 0)
        {
            // tie-break on the minimum doc base
            return (int)(v1) < (int)(v2) ? v1 : v2;
        }
        else if (cmp > 0)
        {
            return v1;
        }

        return v2;
    }

    internal void Accumulate(int docId, float score)
    {
        if (!(docId >= 0 && score >= 0))
            Debug.Fail("docId>=0&&score>=0");
        long encode = (((long)(Float.FloatToIntBits(score))) << 32) | docId;
        acc.Accumulate(encode);
    }

    internal DocAndScore Get()
    {
        long value = acc.Get();
        if (value == long.MinValue)
        {
            return null;
        }

        float score = Float.IntBitsToFloat((int)((value >> 32)));
        int docId = (int)(value);
        return new DocAndScore(docId, score);
    }

    record DocAndScore(int docId, float score) : IComparable<DocAndScore>
    {
        public virtual int CompareTo(DocAndScore o)
        {
            int cmp = Float.Compare(score, o.score);
            if (cmp == 0)
            {
                // tie-break on doc id, lower id has the priority
                return Integer.Compare(o.docId, docId);
            }

            return cmp;
        }
    }
}