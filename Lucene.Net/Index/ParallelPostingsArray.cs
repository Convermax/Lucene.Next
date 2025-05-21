using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
internal class ParallelPostingsArray
{
    internal static readonly int BYTES_PER_POSTING = 3 * sizeof(int);
    internal readonly int size;
    // maps term ID to the terms's text start in the bytesHash
    internal readonly int[] textStarts;
    // maps term ID to current stream address
    internal readonly int[] addressOffset;
    // maps term ID to stream start offset in the byte pool
    internal readonly int[] byteStarts;
    internal ParallelPostingsArray(int size)
    {
        this.size = size;
        textStarts = new int[size];
        addressOffset = new int[size];
        byteStarts = new int[size];
    }

    internal virtual int BytesPerPosting()
    {
        return BYTES_PER_POSTING;
    }

    internal virtual ParallelPostingsArray NewInstance(int size)
    {
        return new ParallelPostingsArray(size);
    }

    internal ParallelPostingsArray Grow()
    {
        int newSize = ArrayUtil.Oversize(size + 1, BytesPerPosting());
        ParallelPostingsArray newArray = NewInstance(newSize);
        CopyTo(newArray, size);
        return newArray;
    }

    internal virtual void CopyTo(ParallelPostingsArray toArray, int numToCopy)
    {
        Array.Copy(textStarts, 0, toArray.textStarts, 0, numToCopy);
        Array.Copy(addressOffset, 0, toArray.addressOffset, 0, numToCopy);
        Array.Copy(byteStarts, 0, toArray.byteStarts, 0, numToCopy);
    }
}