using Org.Apache.Lucene.Store;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Packed;
public sealed class DirectMonotonicReader : Org.Apache.Lucene.Search.LongValues
{
    /// <summary>
    /// In-memory metadata that needs to be kept around for {@link DirectMonotonicReader} to read data
    /// from disk.
    /// </summary>
    public class Meta
    {
        // Use a shift of 63 so that there would be a single block regardless of the number of values.
        private static readonly Meta SINGLE_ZERO_BLOCK = new Meta(1, 63);
        private readonly int blockShift;
        private readonly int numBlocks;
        private readonly long[] mins;
        private readonly float[] avgs;
        private readonly byte[] bpvs;
        private readonly long[] offsets;
        internal Meta(long numValues, int blockShift)
        {
            this.blockShift = blockShift;
            long numBlocks = numValues >>> blockShift;
            if ((numBlocks << blockShift) < numValues)
            {
                numBlocks += 1;
            }

            this.numBlocks = (int)(numBlocks);
            this.mins = new long[this.numBlocks];
            this.avgs = new float[this.numBlocks];
            this.bpvs = new byte[this.numBlocks];
            this.offsets = new long[this.numBlocks];
        }
    }

    /// <summary>
    /// Load metadata from the given {@link IndexInput}.
    /// </summary>
    /// <remarks>@seeDirectMonotonicReader#getInstance(Meta, RandomAccessInput)</remarks>
    public static Meta LoadMeta(IndexInput metaIn, long numValues, int blockShift)
    {
        bool allValuesZero = true;
        Meta meta = new Meta(numValues, blockShift);
        for (int i = 0; i < meta.numBlocks; ++i)
        {
            long min = metaIn.ReadLong();
            meta.mins[i] = min;
            int avgInt = metaIn.ReadInt();
            meta.avgs[i] = Float.IntBitsToFloat(avgInt);
            meta.offsets[i] = metaIn.ReadLong();
            byte bpvs = metaIn.ReadByte();
            meta.bpvs[i] = bpvs;
            allValuesZero = allValuesZero && min == 0 && avgInt == 0 && bpvs == 0;
        }

        // save heap in case all values are zero
        return allValuesZero ? Meta.SINGLE_ZERO_BLOCK : meta;
    }

    /// <summary>
    /// Retrieves a non-merging instance from the specified slice.
    /// </summary>
    public static DirectMonotonicReader GetInstance(Meta meta, RandomAccessInput data)
    {
        return GetInstance(meta, data, false);
    }

    /// <summary>
    /// Retrieves an instance from the specified slice.
    /// </summary>
    public static DirectMonotonicReader GetInstance(Meta meta, RandomAccessInput data, bool merging)
    {
        Org.Apache.Lucene.Search.LongValues[] readers = new Org.Apache.Lucene.Search.LongValues[meta.numBlocks];
        for (int i = 0; i < meta.numBlocks; ++i)
        {
            if (meta.bpvs[i] == 0)
            {
                readers[i] = LongValues.ZEROES;
            }
            else if (merging && i < meta.numBlocks - 1 && meta.blockShift >= DirectReader.MERGE_BUFFER_SHIFT)
            {
                readers[i] = DirectReader.GetMergeInstance(data, meta.bpvs[i], meta.offsets[i], 1 << meta.blockShift);
            }
            else
            {
                readers[i] = DirectReader.GetInstance(data, meta.bpvs[i], meta.offsets[i]);
            }
        }

        return new DirectMonotonicReader(meta.blockShift, readers, meta.mins, meta.avgs, meta.bpvs);
    }

    private readonly int blockShift;
    private readonly long blockMask;
    private readonly Org.Apache.Lucene.Search.LongValues[] readers;
    private readonly long[] mins;
    private readonly float[] avgs;
    private readonly byte[] bpvs;
    private DirectMonotonicReader(int blockShift, Org.Apache.Lucene.Search.LongValues[] readers, long[] mins, float[] avgs, byte[] bpvs)
    {
        this.blockShift = blockShift;
        this.blockMask = (1 << blockShift) - 1;
        this.readers = readers;
        this.mins = mins;
        this.avgs = avgs;
        this.bpvs = bpvs;
        if (readers.Length != mins.Length || readers.Length != avgs.Length || readers.Length != bpvs.Length)
        {
            throw new ArgumentException();
        }
    }

    public long Get(long index)
    {
        int block = (int)((index >>> blockShift));
        long blockIndex = index & blockMask;
        long delta = readers[block][blockIndex];
        return mins[block] + (long)((avgs[block] * blockIndex)) + delta;
    }

    /// <summary>
    /// Get lower/upper bounds for the value at a given index without hitting the direct reader.
    /// </summary>
    private long[] GetBounds(long index)
    {
        int block = Math.ToIntExact(index >>> blockShift);
        long blockIndex = index & blockMask;
        long lowerBound = mins[block] + (long)((avgs[block] * blockIndex));
        long upperBound = lowerBound + (1 << bpvs[block]) - 1;
        if (bpvs[block] == 64 || upperBound < lowerBound)
        {
            // overflow
            return new long[]
            {
                long.MinValue,
                long.MaxValue
            };
        }
        else
        {
            return new long[]
            {
                lowerBound,
                upperBound
            };
        }
    }

    /// <summary>
    /// Return the index of a key if it exists, or its insertion point otherwise like {@link
    /// Arrays#binarySearch(long[], int, int, long)}.
    /// </summary>
    /// <remarks>@seeArrays#binarySearch(long[], int, int, long)</remarks>
    public long BinarySearch(long fromIndex, long toIndex, long key)
    {
        if (fromIndex < 0 || fromIndex > toIndex)
        {
            throw new ArgumentException("fromIndex=" + fromIndex + ",toIndex=" + toIndex);
        }

        long lo = fromIndex;
        long hi = toIndex - 1;
        while (lo <= hi)
        {
            long mid = (lo + hi) >>> 1;
            // hitting the direct readers, since they might hit a page fault.
            long[] bounds = GetBounds(mid);
            if (bounds[1] < key)
            {
                lo = mid + 1;
            }
            else if (bounds[0] > key)
            {
                hi = mid - 1;
            }
            else
            {
                long midVal = Get(mid);
                if (midVal < key)
                {
                    lo = mid + 1;
                }
                else if (midVal > key)
                {
                    hi = mid - 1;
                }
                else
                {
                    return mid;
                }
            }
        }

        return -1 - lo;
    }

    public override bool AdvanceExact(int doc)
    {
        throw new NotImplementedException();
    }

    public override long LongValue()
    {
        throw new NotImplementedException();
    }

    public long this[long index]
    {
        get
        {
            return Get(index);
        }
    }
}