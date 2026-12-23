using Lucene.Analysis;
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

namespace Lucene.Analysis.Charfilter;
public abstract class BaseCharFilter : CharFilter
{
    private int[] offsets;
    private int[] diffs;
    private int size = 0;
    public BaseCharFilter(System.IO.TextReader @in) : base(@in)
    {
    }

    /// <summary>
    /// Retrieve the corrected offset.
    /// </summary>
    protected override int Correct(int currentOff)
    {
        if (offsets == null)
        {
            return currentOff;
        }

        int index = DummyArrays.BinarySearch(offsets, 0, size, currentOff);
        if (index < -1)
        {
            index = -2 - index;
        }

        int diff = index < 0 ? 0 : diffs[index];
        return currentOff + diff;
    }

    protected virtual int GetLastCumulativeDiff()
    {
        return offsets == null ? 0 : diffs[size - 1];
    }

    /// <summary>
    /// Adds an offset correction mapping at the given output stream offset.
    /// 
    /// <p>Assumption: the offset given with each successive call to this method will not be smaller
    /// than the offset given at the previous invocation.
    /// </summary>
    /// <param name = "off">The output stream offset at which to apply the correction</param>
    /// <param name = "cumulativeDiff">The input offset is given by adding this to the output offset</param>
    protected virtual void AddOffCorrectMap(int off, int cumulativeDiff)
    {
        if (offsets == null)
        {
            offsets = new int[64];
            diffs = new int[64];
        }
        else if (size == offsets.Length)
        {
            offsets = ArrayUtil.Grow(offsets);
            diffs = ArrayUtil.Grow(diffs);
        }

        if (Asserts.Enabled && !((size == 0 || off >= offsets[size - 1])))
            throw new InvalidOperationException("Offset #" + size + "(" + off + ") is less than the last recorded offset " + offsets[size - 1] + "\n" + DummyArrays.ToString(offsets) + "\n" + DummyArrays.ToString(diffs));
        if (size == 0 || off != offsets[size - 1])
        {
            offsets[size] = off;
            diffs[size++] = cumulativeDiff;
        }
        else
        {
            // Overwrite the diff at the last recorded offset
            diffs[size - 1] = cumulativeDiff;
        }
    }
}