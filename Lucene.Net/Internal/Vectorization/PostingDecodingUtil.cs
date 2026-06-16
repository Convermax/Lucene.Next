using Lucene.Store;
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

namespace Lucene.Internal.Vectorization;
public class PostingDecodingUtil
{
    /// <summary>
    /// The wrapper {@link IndexInput}.
    /// </summary>
    public readonly IndexInput @in;
    /// <summary>
    /// Sole constructor, called by sub-classes.
    /// </summary>
    protected PostingDecodingUtil(IndexInput @in)
    {
        this.@in = @in;
    }

    /// <summary>
    /// Core methods for decoding blocks of docs / freqs / positions / offsets.
    /// 
    /// <ul>
    ///   <li>Read {@code count} ints.
    ///   <li>For all {@code i} &gt;= 0 so that {@code bShift - i * dec} &gt; 0, apply shift {@code
    ///       bShift - i * dec} and store the result in {@code b} at offset {@code count * i}.
    ///   <li>Apply mask {@code cMask} and store the result in {@code c} starting at offset {@code
    ///       cIndex}.
    /// </ul>
    /// </summary>
    public virtual void SplitInts(int count, int[] b, int bShift, int dec, int bMask, int[] c, int cIndex, int cMask)
    {
        @in.ReadInts(c, cIndex, count);
        int maxIter = (bShift - 1) / dec;
        // Process each shift level across all elements (better for vectorization)
        for (int j = 0; j <= maxIter; ++j)
        {
            int shift = bShift - j * dec;
            int bOffset = count * j;
            // Vectorizable loop: contiguous memory access with simple operations
            for (int i = 0; i < count; ++i)
            {
                b[bOffset + i] = (c[cIndex + i] >>> shift) & bMask;
            }
        }

        // Apply mask to c array (vectorizable)
        for (int i = 0; i < count; ++i)
        {
            c[cIndex + i] &= cMask;
        }
    }
}