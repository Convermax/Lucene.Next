namespace Lucene.Util;

/// <summary>
/// <para>
/// A simple append only random-access <see cref="BytesRef"/> array that stores full copies of the appended
/// bytes in a <see cref="ByteBlockPool"/>.
/// </para>
/// <para>
/// <b>Note: This class is not Thread-Safe!</b>
/// </para>
/// </summary>
/// <remarks>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// </remarks>
public sealed class BytesRefArray : ISortableBytesRefArray
{
    private readonly ByteBlockPool pool;
    private int[] offsets = new int[1];
    private int lastElement = 0;
    private int currentOffset = 0;
    private readonly Counter bytesUsed;
    /// <summary>
    /// Creates a new <see cref="BytesRefArray"/> with a counter to track allocated bytes
    /// </summary>
    public BytesRefArray(Counter bytesUsed)
    {
        this.pool = new ByteBlockPool(new ByteBlockPool.DirectTrackingAllocator(bytesUsed));
        pool.NextBuffer();
        bytesUsed.AddAndGet(RamUsageEstimator.NUM_BYTES_ARRAY_HEADER * (long)sizeof(int));
        this.bytesUsed = bytesUsed;
    }

    /// <summary>
    /// Clears this <see cref="BytesRefArray"/>
    /// </summary>
    public void Clear()
    {
        lastElement = 0;
        currentOffset = 0;
        // TODO: it's trappy that this does not return storage held by int[] offsets array!
        Arrays.Fill(offsets, 0);
        // no need to 0 fill the buffers we control the allocator
        pool.Reset(false, true);
    }

    /// <summary>
    /// Appends a copy of the given <see cref="BytesRef"/> to this <see cref="BytesRefArray"/>.
    /// </summary>
    /// <param name="bytes">the bytes to append</param>
    /// <returns>the index of the appended bytes</returns>
    public int Append(BytesRef bytes)
    {
        if (lastElement >= offsets.Length)
        {
            int oldLen = offsets.Length;
            offsets = ArrayUtil.Grow(offsets, offsets.Length + 1);
            bytesUsed.AddAndGet((offsets.Length - oldLen) * (long)sizeof(int));
        }

        pool.Append(bytes);
        offsets[lastElement++] = currentOffset;
        currentOffset += bytes.length;
        return lastElement - 1;
    }

    /// <summary>
    /// Returns the current size of this <see cref="BytesRefArray"/>
    /// </summary>
    /// <returns>the current size of this <see cref="BytesRefArray"/></returns>
    public int Size()
    {
        return lastElement;
    }

    /// <summary>
    /// Returns the <i>n'th</i> element of this <see cref="BytesRefArray"/>
    /// </summary>
    /// <param name="spare">a spare <see cref="BytesRef"/> instance</param>
    /// <param name="index">the elements index to retrieve</param>
    /// <returns>the <i>n'th</i> element of this <see cref="BytesRefArray"/></returns>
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
    /// Used only by sort below, to set a <see cref="BytesRef"/> with the specified slice, avoiding copying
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
    /// Returns a <see cref="SortState"/> representing the order of elements in this array. This is a
    /// non-destructive operation.
    /// </summary>
    /// <param name="comp">The comparator to compare <see cref="BytesRef"/>s. A radix sort optimization is available
    ///     if the comparator implements <see cref="BytesRefComparator"/></param>
    /// <param name="stable">If the sort needs to be stable</param>
    /// <returns>A <see cref="SortState"/> that could be used in <see cref="BytesRefArray.GetEnumerator(SortState)"/></returns>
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

        private readonly int[] orderedEntries;
        private readonly BytesRefArray pclass;

        public AnonymousStableStringSorter(IComparer<BytesRef> comp, int[] orderedEntries, BytesRefArray pclass) : base(comp)
        {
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

        private readonly int[] orderedEntries;
        private readonly BytesRefArray pclass;

        public AnonymousStringSorter(IComparer<BytesRef> comp, int[] orderedEntries, BytesRefArray pclass) : base(comp)
        {
            this.orderedEntries = orderedEntries;
            this.pclass = pclass;
        }
    }

    /// <summary>
    /// sugar for <see cref="GetEnumerator()"/> with a <c>null</c> comparator
    /// </summary>
    public IBytesRefIterator GetEnumerator()
    {
        return GetEnumerator((SortState)null);
    }

    /// <summary>
    /// <para>
    /// Returns a <see cref="IBytesRefIterator"/> with point in time semantics. The iterator provides access
    /// to all so far appended <see cref="BytesRef"/> instances.
    /// </para>
    /// <para>
    /// If a non <c>null</c> <see cref="IComparer{T}"/> is provided the iterator will iterate the byte
    /// values in the order specified by the comparator. Otherwise the order is the same as the values
    /// were appended.
    /// </para>
    /// <para>
    /// This is a non-destructive operation.
    /// </para>
    /// </summary>
    public IBytesRefIterator GetEnumerator(IComparer<BytesRef> comp)
    {
        return GetEnumerator(Sort(comp, false));
    }

    /// <summary>
    /// Returns an <see cref="IIndexedBytesRefIterator"/> with point in time semantics. The iterator provides
    /// access to all so far appended <see cref="BytesRef"/> instances. If a non-null sortState is specified
    /// then the iterator will iterate the byte values in the order of the sortState; otherwise, the
    /// order is the same as the values were appended.
    /// </summary>
    public IIndexedBytesRefIterator GetEnumerator(SortState sortState)
    {
        int size = Size();
        int[] indices = sortState == null ? null : sortState.indices;
        if (Asserts.Enabled && !(indices == null || indices.Length == size))
            throw new InvalidOperationException(indices.Length + " != " + size);
        BytesRefBuilder spare = new BytesRefBuilder();
        BytesRef result = new BytesRef();
        return new AnonymousIndexedBytesRefIterator(size, indices, spare, result, this);
    }

    private sealed class AnonymousIndexedBytesRefIterator : IIndexedBytesRefIterator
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
    public sealed class SortState : IAccountable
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
    /// An extension of <see cref="IBytesRefIterator"/> that allows retrieving the index of the current
    /// element
    /// </summary>
    public interface IIndexedBytesRefIterator : IBytesRefIterator
    {
        /// <summary>
        /// Returns the ordinal position of the element that was returned in the latest call of <c>Next()</c>. Do not call this method if <c>Next()</c> is not called yet or the last call
        /// returned a null value.
        /// </summary>
        int Ord();
    }
}
