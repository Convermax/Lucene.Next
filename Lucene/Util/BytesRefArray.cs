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

namespace Lucene.Util;
public sealed class BytesRefArray : SortableBytesRefArray
{
    private readonly ByteBlockPool pool;
    private int[] offsets = new int[1];
    private int lastElement = 0;
    private int currentOffset = 0;
    private readonly Counter bytesUsed;
    /// <summary>
    /// Creates a new {@link BytesRefArray} with a counter to track allocated bytes
    /// </summary>
    public BytesRefArray(Counter bytesUsed)
    {
        this.pool = new ByteBlockPool(new ByteBlockPool.DirectTrackingAllocator(bytesUsed));
        pool.NextBuffer();
        bytesUsed.AddAndGet(RamUsageEstimator.NUM_BYTES_ARRAY_HEADER * (long)(sizeof(int)));
        this.bytesUsed = bytesUsed;
    }

    /// <summary>
    /// Clears this {@link BytesRefArray}
    /// </summary>
    public void Clear()
    {
        lastElement = 0;
        currentOffset = 0;
        // TODO: it's trappy that this does not return storage held by int[] offsets array!
        DummyArrays.Fill(offsets, 0);
        // no need to 0 fill the buffers we control the allocator
        pool.Reset(false, true);
    }

    /// <summary>
    /// Appends a copy of the given {@link BytesRef} to this {@link BytesRefArray}.
    /// </summary>
    /// <param name = "bytes">the bytes to append</param>
    /// <returns>the index of the appended bytes</returns>
    public int Append(BytesRef bytes)
    {
        if (lastElement >= offsets.Length)
        {
            int oldLen = offsets.Length;
            offsets = ArrayUtil.Grow(offsets, offsets.Length + 1);
            bytesUsed.AddAndGet((offsets.Length - oldLen) * (long)(sizeof(int)));
        }

        pool.Append(bytes);
        offsets[lastElement++] = currentOffset;
        currentOffset += bytes.length;
        return lastElement - 1;
    }

    /// <summary>
    /// Returns the current size of this {@link BytesRefArray}
    /// </summary>
    /// <returns>the current size of this {@link BytesRefArray}</returns>
    public int Size()
    {
        return lastElement;
    }

    /// <summary>
    /// Returns the <i>n'th</i> element of this {@link BytesRefArray}
    /// </summary>
    /// <param name = "spare">a spare {@link BytesRef} instance</param>
    /// <param name = "index">the elements index to retrieve</param>
    /// <returns>the <i>n'th</i> element of this {@link BytesRefArray}</returns>
    public BytesRef Get(BytesRefBuilder spare, int index)
    {
        Objects.CheckIndex(index, lastElement);
        int offset = offsets[index];
        int length = index == lastElement - 1 ? currentOffset - offset : offsets[index + 1] - offset;
        spare.GrowNoCopy(length);
        spare.SetLength(length);
        pool.ReadBytes(offset, spare.Bytes(), 0, spare.Length());
        return spare.Get();
    }

    /// <summary>
    /// Used only by sort below, to set a {@link BytesRef} with the specified slice, avoiding copying
    /// bytes in the common case when the slice is contained in a single block in the byte block pool.
    /// </summary>
    private void SetBytesRef(BytesRefBuilder spare, BytesRef result, int index)
    {
        Objects.CheckIndex(index, lastElement);
        int offset = offsets[index];
        int length;
        if (index == lastElement - 1)
        {
            length = currentOffset - offset;
        }
        else
        {
            length = offsets[index + 1] - offset;
        }

        pool.SetBytesRef(spare, result, offset, length);
    }

    /// <summary>
    /// Returns a {@link SortState} representing the order of elements in this array. This is a
    /// non-destructive operation.
    /// </summary>
    /// <param name = "comp">The comparator to compare {@link BytesRef}s. A radix sort optimization is available
    ///     if the comparator implements {@link BytesRefComparator}</param>
    /// <param name = "stable">If the sort needs to be stable</param>
    /// <returns>A {@link SortState} that could be used in {@link BytesRefArray#iterator(SortState)}</returns>
    public SortState Sort(IComparer<BytesRef> comp, bool stable)
    {
        int[] orderedEntries = new int[Size()];
        for (int i = 0; i < orderedEntries.Length; i++)
        {
            orderedEntries[i] = i;
        }

        StringSorter sorter;
        if (stable)
        {
            sorter = new AnonymousStableStringSorter(comp, orderedEntries, this);
        }
        else
        {
            sorter = new AnonymousStringSorter(comp, orderedEntries, this);
        }

        sorter.Sort(0, Size());
        return new SortState(orderedEntries);
    }

    private sealed class AnonymousStableStringSorter : StableStringSorter
    {
        private readonly int[] tmp;
        protected override void Get(BytesRefBuilder builder, BytesRef result, int i)
        {
            this.pclass.SetBytesRef(builder, result, orderedEntries[i]);
        }

        protected override void Save(int i, int j)
        {
            tmp[j] = orderedEntries[i];
        }

        protected override void Restore(int i, int j)
        {
            Array.Copy(tmp, i, orderedEntries, i, j - i);
        }

        protected override void Swap(int i, int j)
        {
            int o = orderedEntries[i];
            orderedEntries[i] = orderedEntries[j];
            orderedEntries[j] = o;
        }

        private readonly System.Collections.Generic.IComparer<Lucene.Util.BytesRef> comp;
        private readonly int[] orderedEntries;
        private readonly BytesRefArray pclass;

        public AnonymousStableStringSorter(System.Collections.Generic.IComparer<Lucene.Util.BytesRef> comp, int[] orderedEntries, BytesRefArray pclass) : base(comp)
        {
            this.comp = comp;
            this.orderedEntries = orderedEntries;
            this.pclass = pclass;
            tmp = new int[this.pclass.Size()];
        }
    }

    private sealed class AnonymousStringSorter : StringSorter
    {
        protected override void Get(BytesRefBuilder builder, BytesRef result, int i)
        {
            this.pclass.SetBytesRef(builder, result, orderedEntries[i]);
        }

        protected override void Swap(int i, int j)
        {
            int o = orderedEntries[i];
            orderedEntries[i] = orderedEntries[j];
            orderedEntries[j] = o;
        }

        private readonly System.Collections.Generic.IComparer<Lucene.Util.BytesRef> comp;
        private readonly int[] orderedEntries;
        private readonly BytesRefArray pclass;

        public AnonymousStringSorter(System.Collections.Generic.IComparer<Lucene.Util.BytesRef> comp, int[] orderedEntries, BytesRefArray pclass) : base(comp)
        {
            this.comp = comp;
            this.orderedEntries = orderedEntries;
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// sugar for {@link #iterator(Comparator)} with a <code>null</code> comparator
    /// </summary>
    public BytesRefIterator GetEnumerator()
    {
        return GetEnumerator((SortState)(null));
    }

    /// <summary>
    /// Returns a {@link BytesRefIterator} with point in time semantics. The iterator provides access
    /// to all so far appended {@link BytesRef} instances.
    /// 
    /// <p>If a non <code>null</code> {@link Comparator} is provided the iterator will iterate the byte
    /// values in the order specified by the comparator. Otherwise the order is the same as the values
    /// were appended.
    /// 
    /// <p>This is a non-destructive operation.
    /// </summary>
    public BytesRefIterator GetEnumerator(IComparer<BytesRef> comp)
    {
        return GetEnumerator(Sort(comp, false));
    }

    /// <summary>
    /// Returns an {@link IndexedBytesRefIterator} with point in time semantics. The iterator provides
    /// access to all so far appended {@link BytesRef} instances. If a non-null sortState is specified
    /// then the iterator will iterate the byte values in the order of the sortState; otherwise, the
    /// order is the same as the values were appended.
    /// </summary>
    public IndexedBytesRefIterator GetEnumerator(SortState sortState)
    {
        int size = Size();
        int[] indices = sortState == null ? null : sortState.indices;
        if (Asserts.Enabled && !(indices == null || indices.Length == size))
            throw new InvalidOperationException(indices.Length + " != " + size);
        BytesRefBuilder spare = new BytesRefBuilder();
        BytesRef result = new BytesRef();
        return new AnonymousIndexedBytesRefIterator(size, indices, spare, result, this);
    }

    private sealed class AnonymousIndexedBytesRefIterator : IndexedBytesRefIterator
    {
        internal int pos = -1;
        internal int ord = 0;
        public BytesRef Next()
        {
            ++pos;
            if (pos < size)
            {
                ord = indices == null ? pos : indices[pos];
                this.pclass.SetBytesRef(spare, result, ord);
                return result;
            }

            return null;
        }

        public int Ord()
        {
            return ord;
        }

        private readonly int size;
        private readonly int[] indices;
        private readonly BytesRefBuilder spare;
        private readonly BytesRef result;
        private readonly BytesRefArray pclass;

        public AnonymousIndexedBytesRefIterator(int size, int[] indices, BytesRefBuilder spare, BytesRef result, BytesRefArray pclass)
        {
            this.size = size;
            this.indices = indices;
            this.spare = spare;
            this.result = result;
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// Used to iterate the elements of an array in a given order.
    /// </summary>
    public sealed class SortState : Accountable
    {
        internal readonly int[] indices;
        internal SortState(int[] indices)
        {
            this.indices = indices;
        }

        public long RamBytesUsed()
        {
            return RamUsageEstimator.NUM_BYTES_ARRAY_HEADER + indices.Length * sizeof(int);
        }
    }

    /// <summary>
    /// An extension of {@link BytesRefIterator} that allows retrieving the index of the current
    /// element
    /// </summary>
    public interface IndexedBytesRefIterator : BytesRefIterator
    {
        /// <summary>
        /// Returns the ordinal position of the element that was returned in the latest call of {@link
        /// #next()}. Do not call this method if {@link #next()} is not called yet or the last call
        /// returned a null value.
        /// </summary>
        int Ord();
    }
}