using static Lucene.Util.Packed.PackedInts;
using Lucene.Document.Column;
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

namespace Lucene.Util.Packed;
public class PackedLongValues : Lucene.Util.LongValues, Accountable
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(PackedLongValues));
    public static readonly int DEFAULT_PAGE_SIZE = 256;
    internal static readonly int MIN_PAGE_SIZE = 64;
    // More than 1M doesn't really makes sense with these appending buffers
    // since their goal is to try to have small numbers of bits per value
    internal static readonly int MAX_PAGE_SIZE = 1 << 20;
    /// <summary>
    /// Return a new {@link Builder} that will compress efficiently positive integers.
    /// </summary>
    public static PackedLongValues.Builder PackedBuilder(int pageSize, float acceptableOverheadRatio)
    {
        return new PackedLongValues.Builder(pageSize, acceptableOverheadRatio);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#packedBuilder(int, float)</remarks>
    public static PackedLongValues.Builder PackedBuilder(float acceptableOverheadRatio)
    {
        return PackedBuilder(DEFAULT_PAGE_SIZE, acceptableOverheadRatio);
    }

    /// <summary>
    /// Return a new {@link Builder} that will compress efficiently integers that are close to each
    /// other.
    /// </summary>
    public static PackedLongValues.Builder DeltaPackedBuilder(int pageSize, float acceptableOverheadRatio)
    {
        return new DeltaPackedLongValues.Builder(pageSize, acceptableOverheadRatio);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#deltaPackedBuilder(int, float)</remarks>
    public static PackedLongValues.Builder DeltaPackedBuilder(float acceptableOverheadRatio)
    {
        return DeltaPackedBuilder(DEFAULT_PAGE_SIZE, acceptableOverheadRatio);
    }

    /// <summary>
    /// Return a new {@link Builder} that will compress efficiently integers that would be a monotonic
    /// function of their index.
    /// </summary>
    public static PackedLongValues.Builder MonotonicBuilder(int pageSize, float acceptableOverheadRatio)
    {
        return new MonotonicLongValues.Builder(pageSize, acceptableOverheadRatio);
    }

    /// <summary>
    /// </summary>
    /// <remarks>@see#monotonicBuilder(int, float)</remarks>
    public static PackedLongValues.Builder MonotonicBuilder(float acceptableOverheadRatio)
    {
        return MonotonicBuilder(DEFAULT_PAGE_SIZE, acceptableOverheadRatio);
    }

    internal readonly PackedInts.Reader[] values;
    internal readonly int pageShift, pageMask;
    private readonly long size;
    private readonly long ramBytesUsed;
    internal PackedLongValues(int pageShift, int pageMask, PackedInts.Reader[] values, long size, long ramBytesUsed)
    {
        this.pageShift = pageShift;
        this.pageMask = pageMask;
        this.values = values;
        this.size = size;
        this.ramBytesUsed = ramBytesUsed;
    }

    /// <summary>
    /// Get the number of values in this array.
    /// </summary>
    public long Size()
    {
        return size;
    }

    internal virtual int DecodeBlock(int block, long[] dest)
    {
        PackedInts.Reader vals = values[block];
        int size = vals.Size();
        for (int k = 0; k < size;)
        {
            k += vals.Get(k, dest, k, size - k);
        }

        return size;
    }

    internal virtual long Get(int block, int element)
    {
        return values[block][element];
    }

    public override long Get(long index)
    {
        if (Asserts.Enabled && !(index >= 0 && index < Size()))
            throw new InvalidOperationException("index>=0&&index<Size()");
        int block = (int)((index >> pageShift));
        int element = (int)((index & pageMask));
        return Get(block, element);
    }

    public virtual long RamBytesUsed()
    {
        return ramBytesUsed;
    }

    /// <summary>
    /// Return an iterator over the values of this array.
    /// </summary>
    public virtual Iterator GetEnumerator()
    {
        return new Iterator(this);
    }

    /// <summary>
    /// An iterator over long values.
    /// </summary>
    public sealed class Iterator
    {
        private readonly PackedLongValues pclass;
        internal readonly long[] currentValues;
        internal int vOff, pOff;
        // number of entries of the current page
        internal int currentCount;
        internal Iterator(PackedLongValues pclass)
        {
            this.pclass = pclass;
            currentValues = new long[(int)(Math.Min(this.pclass.size, this.pclass.pageMask + 1))];
            vOff = pOff = 0;
            FillBlock();
        }

        private void FillBlock()
        {
            if (vOff == this.pclass.values.Length)
            {
                currentCount = 0;
            }
            else
            {
                currentCount = this.pclass.DecodeBlock(vOff, currentValues);
                if (Asserts.Enabled && !(currentCount > 0))
                    throw new InvalidOperationException("currentCount>0");
            }
        }

        /// <summary>
        /// Whether or not there are remaining values.
        /// </summary>
        public bool HasNext()
        {
            return pOff < currentCount;
        }

        /// <summary>
        /// Return the next long in the buffer.
        /// </summary>
        public long Next()
        {
            if (Asserts.Enabled && !(HasNext()))
                throw new InvalidOperationException("HasNext()");
            long result = currentValues[pOff++];
            if (pOff == currentCount)
            {
                vOff += 1;
                pOff = 0;
                FillBlock();
            }

            return result;
        }
    }

    /// <summary>
    /// A Builder for a {@link PackedLongValues} instance.
    /// </summary>
    public class Builder : Accountable
    {
        private static readonly int INITIAL_PAGE_COUNT = 16;
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(Builder));
        internal readonly int pageShift, pageMask;
        internal readonly float acceptableOverheadRatio;
        internal long[] pending;
        internal long size;
        internal PackedInts.Reader[] values;
        internal long ramBytesUsed;
        internal int valuesOff;
        internal int pendingOff;
        internal Builder(int pageSize, float acceptableOverheadRatio)
        {
            pageShift = CheckBlockSize(pageSize, MIN_PAGE_SIZE, MAX_PAGE_SIZE);
            pageMask = pageSize - 1;
            this.acceptableOverheadRatio = acceptableOverheadRatio;
            values = new PackedInts.Reader[INITIAL_PAGE_COUNT];
            pending = new long[pageSize];
            valuesOff = 0;
            pendingOff = 0;
            size = 0;
            ramBytesUsed = BaseRamBytesUsed() + RamUsageEstimator.SizeOf(pending) + RamUsageEstimator.ShallowSizeOf(values);
        }

        /// <summary>
        /// Build a {@link PackedLongValues} instance that contains values that have been added to this
        /// builder. This operation is destructive.
        /// </summary>
        public virtual PackedLongValues Build()
        {
            Finish();
            pending = null;
            PackedInts.Reader[] values = ArrayUtil.CopyOfSubArray(this.values, 0, valuesOff);
            long ramBytesUsed = PackedLongValues.BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(values);
            return new PackedLongValues(pageShift, pageMask, values, size, ramBytesUsed);
        }

        internal virtual long BaseRamBytesUsed()
        {
            return BASE_RAM_BYTES_USED;
        }

        public long RamBytesUsed()
        {
            return ramBytesUsed;
        }

        /// <summary>
        /// Return the number of elements that have been added to this builder.
        /// </summary>
        public long Size()
        {
            return size;
        }

        /// <summary>
        /// Add a new element to this builder.
        /// </summary>
        public virtual Builder Add(long l)
        {
            if (pending == null)
            {
                throw new InvalidOperationException("Cannot be reused after build()");
            }

            PackIfFull();
            pending[pendingOff++] = l;
            size += 1;
            return this;
        }

        /// <summary>
        /// Add {@code count} copies of {@code value} in bulk.
        /// </summary>
        public virtual Builder Add(long value, int count)
        {
            if (pending == null)
            {
                throw new InvalidOperationException("Cannot be reused after build()");
            }

            while (count > 0)
            {
                PackIfFull();
                int toFill = Math.Min(count, pending.Length - pendingOff);
                DummyArrays.Fill(pending, pendingOff, pendingOff + toFill, value);
                pendingOff += toFill;
                count -= toFill;
                size += toFill;
            }

            return this;
        }

        /// <summary>
        /// Add all values produced by the given {@link LongValuesCursor} in bulk. The cursor's {@link
        /// LongValuesCursor#size()} is used as the bounds: exactly that many values are pulled.
        /// </summary>
        public virtual Builder Add(LongValuesCursor cursor)
        {
            if (pending == null)
            {
                throw new InvalidOperationException("Cannot be reused after build()");
            }

            int remaining = cursor.Size();
            while (remaining > 0)
            {
                PackIfFull();
                int toFill = Math.Min(remaining, pending.Length - pendingOff);
                cursor.FillDocValues(pending, pendingOff, toFill);
                pendingOff += toFill;
                remaining -= toFill;
                size += toFill;
            }

            return this;
        }

        private void PackIfFull()
        {
            if (pendingOff == pending.Length)
            {
                if (values.Length == valuesOff)
                {
                    int newLength = ArrayUtil.Oversize(valuesOff + 1, 8);
                    Grow(newLength);
                }

                Pack();
            }
        }

        internal void Finish()
        {
            if (pendingOff > 0)
            {
                if (values.Length == valuesOff)
                {
                    Grow(valuesOff + 1);
                }

                Pack();
            }
        }

        private void Pack()
        {
            Pack(pending, pendingOff, valuesOff, acceptableOverheadRatio);
            ramBytesUsed += values[valuesOff].RamBytesUsed();
            valuesOff += 1;
            // reset pending buffer
            pendingOff = 0;
        }

        internal virtual void Pack(long[] values, int numValues, int block, float acceptableOverheadRatio)
        {
            if (Asserts.Enabled && !(numValues > 0))
                throw new InvalidOperationException("numValues>0");
            // compute max delta
            long minValue = values[0];
            long maxValue = values[0];
            for (int i = 1; i < numValues; ++i)
            {
                minValue = Math.Min(minValue, values[i]);
                maxValue = Math.Max(maxValue, values[i]);
            }

            // build a new packed reader
            if (minValue == 0 && maxValue == 0)
            {
                this.values[block] = PackedInts.NullReader.ForCount(numValues);
            }
            else
            {
                int bitsRequired = minValue < 0 ? 64 : PackedInts.BitsRequired(maxValue);
                PackedInts.Mutable mutable = PackedInts.GetMutable(numValues, bitsRequired, acceptableOverheadRatio);
                for (int i = 0; i < numValues;)
                {
                    i += mutable.Set(i, values, i, numValues - i);
                }

                this.values[block] = mutable;
            }
        }

        internal virtual void Grow(int newBlockCount)
        {
            ramBytesUsed -= RamUsageEstimator.ShallowSizeOf(values);
            values = ArrayUtil.GrowExact(values, newBlockCount);
            ramBytesUsed += RamUsageEstimator.ShallowSizeOf(values);
        }
    }

    public long this[long index]
    {
        get
        {
            return Get(index);
        }
    }
}