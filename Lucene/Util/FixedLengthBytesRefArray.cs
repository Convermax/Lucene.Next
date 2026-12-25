namespace Lucene.Util;

/// <summary>
/// <para>
/// Just like <see cref="BytesRefArray"/> except all values have the same length.
/// </para>
/// <para>
/// <b>Note: This class is not Thread-Safe!</b>
/// </para>
/// </summary>
/// <remarks>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// </remarks>
public sealed class FixedLengthBytesRefArray : ISortableBytesRefArray
{
    private readonly int valueLength;
    private readonly int valuesPerBlock;
    /// <summary>
    /// How many values have been appended
    /// </summary>
    private int size;
    /// <summary>
    /// How many blocks are used
    /// </summary>
    private int currentBlock = -1;
    private int nextEntry;
    private byte[][] blocks;
    /// <summary>
    /// Creates a new <see cref="BytesRefArray"/> with a counter to track allocated bytes
    /// </summary>
    public FixedLengthBytesRefArray(int valueLength)
    {
        this.valueLength = valueLength;
        // ~32K per page, unless each value is > 32K:
        valuesPerBlock = Math.Max(1, 32768 / valueLength);
        nextEntry = valuesPerBlock;
        blocks = new byte[0][];
    }

    /// <summary>
    /// Clears this <see cref="BytesRefArray"/>
    /// </summary>
    public void Clear()
    {
        size = 0;
        blocks = new byte[0][];
        currentBlock = -1;
        nextEntry = valuesPerBlock;
    }

    /// <summary>
    /// Appends a copy of the given <see cref="BytesRef"/> to this <see cref="BytesRefArray"/>.
    /// </summary>
    /// <param name="bytes">the bytes to append</param>
    /// <returns>the index of the appended bytes</returns>
    public int Append(BytesRef bytes)
    {
        if (bytes.length != valueLength)
        {
            throw new ArgumentException("value length is " + bytes.length + " but is supposed to always be " + valueLength);
        }

        if (nextEntry == valuesPerBlock)
        {
            currentBlock++;
            if (currentBlock == blocks.Length)
            {
                int size = ArrayUtil.Oversize(currentBlock + 1, RamUsageEstimator.NUM_BYTES_OBJECT_REF);
                byte[][] next = new byte[size][];
                Array.Copy(blocks, 0, next, 0, blocks.Length);
                blocks = next;
            }

            blocks[currentBlock] = new byte[valuesPerBlock * valueLength];
            nextEntry = 0;
        }

        Array.Copy(bytes.bytes, bytes.offset, blocks[currentBlock], nextEntry * valueLength, valueLength);
        nextEntry++;
        return size++;
    }

    /// <summary>
    /// Returns the <i>n'th</i> element of this <see cref="FixedLengthBytesRefArray"/>
    /// </summary>
    /// <param name="spare">a spare <see cref="BytesRef"/> instance. The length of this spare should be equal to the
    ///     fixed length.</param>
    /// <param name="index">the elements index to retrieve</param>
    /// <returns>the <i>n'th</i> element of this <see cref="FixedLengthBytesRefArray"/></returns>
    public BytesRef Get(BytesRef spare, int index)
    {
        Objects.CheckIndex(index, size);
        if (Asserts.Enabled && !(spare.length == valueLength))
            throw new InvalidOperationException("spare.length==valueLength");
        int block = index / valuesPerBlock;
        int pos = index % valuesPerBlock;
        spare.bytes = blocks[block];
        spare.offset = pos * valueLength;
        return spare;
    }

    /// <summary>
    /// Returns the current size of this <see cref="FixedLengthBytesRefArray"/>
    /// </summary>
    /// <returns>the current size of this <see cref="FixedLengthBytesRefArray"/></returns>
    public int Size()
    {
        return size;
    }

    private int[] Sort(IComparer<BytesRef> comp)
    {
        int[] orderedEntries = new int[Size()];
        for (int i = 0; i < orderedEntries.Length; i++)
        {
            orderedEntries[i] = i;
        }

        new AnonymousStringSorter(comp, this, orderedEntries).Sort(0, Size());
        return orderedEntries;
    }

    private sealed class AnonymousStringSorter : StringSorter
    {
        protected override void Get(BytesRefBuilder builder, BytesRef result, int i)
        {
            int index = orderedEntries[i];
            result.bytes = this.pclass.blocks[index / this.pclass.valuesPerBlock];
            result.offset = (index % this.pclass.valuesPerBlock) * this.pclass.valueLength;
        }

        protected override void Swap(int i, int j)
        {
            int o = orderedEntries[i];
            orderedEntries[i] = orderedEntries[j];
            orderedEntries[j] = o;
        }

        private readonly FixedLengthBytesRefArray pclass;
        private readonly int[] orderedEntries;
        public AnonymousStringSorter(IComparer<BytesRef> comp, FixedLengthBytesRefArray pclass, int[] orderedEntries) : base(comp)
        {
            this.pclass = pclass;
            this.orderedEntries = orderedEntries;
            scratchBytes1.length = this.pclass.valueLength;
            scratchBytes2.length = this.pclass.valueLength;
            pivot.length = this.pclass.valueLength;
        }
    }

    /// <summary>
    /// <para>
    /// Returns a <see cref="IBytesRefIterator"/> with point in time semantics. The iterator provides access
    /// to all so far appended <see cref="BytesRef"/> instances.
    /// </para>
    /// <para>
    /// The iterator will iterate the byte values in the order specified by the comparator.
    /// </para>
    /// <para>
    /// This is a non-destructive operation.
    /// </para>
    /// </summary>
    public IBytesRefIterator GetEnumerator(IComparer<BytesRef> comp)
    {
        BytesRef result = new BytesRef();
        result.length = valueLength;
        int size = Size();
        int[] indices = Sort(comp);
        return new AnonymousBytesRefIterator(this, indices, result, size);
    }

    private sealed class AnonymousBytesRefIterator : IBytesRefIterator
    {
        internal int pos = 0;
        public BytesRef Next()
        {
            if (pos < size)
            {
                int index = indices[pos];
                pos++;
                result.bytes = this.pclass.blocks[index / this.pclass.valuesPerBlock];
                result.offset = (index % this.pclass.valuesPerBlock) * this.pclass.valueLength;
                return result;
            }

            return null;
        }

        private readonly FixedLengthBytesRefArray pclass;
        private readonly int[] indices;
        private readonly BytesRef result;
        private readonly int size;
        public AnonymousBytesRefIterator(FixedLengthBytesRefArray pclass, int[] indices, BytesRef result, int size)
        {
            this.pclass = pclass;
            this.indices = indices;
            this.result = result;
            this.size = size;
        }
    }
}
