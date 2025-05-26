using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Internal.Vectorization;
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
    ///   <li>Read {@code count} longs.
    ///   <li>For all {@code i} &gt;= 0 so that {@code bShift - i * dec} &gt; 0, apply shift {@code
    ///       bShift - i * dec} and store the result in {@code b} at offset {@code count * i}.
    ///   <li>Apply mask {@code cMask} and store the result in {@code c} starting at offset {@code
    ///       cIndex}.
    /// </ul>
    /// </summary>
    public virtual void SplitLongs(int count, long[] b, int bShift, int dec, long bMask, long[] c, int cIndex, long cMask)
    {
        // Default implementation, which takes advantage of the C2 compiler's loop unrolling and
        // auto-vectorization.
        @in.ReadLongs(c, cIndex, count);
        int maxIter = (bShift - 1) / dec;
        for (int i = 0; i < count; ++i)
        {
            for (int j = 0; j <= maxIter; ++j)
            {
                b[count * j + i] = (c[cIndex + i] >>> (bShift - j * dec)) & bMask;
            }

            c[cIndex + i] &= cMask;
        }
    }
}