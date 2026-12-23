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
public sealed class FixedLengthBytesRefArray : SortableBytesRefArray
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
    /// Creates a new {@link BytesRefArray} with a counter to track allocated bytes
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
    /// Clears this {@link BytesRefArray}
    /// </summary>
    public void Clear()
    {
        size = 0;
        blocks = new byte[0][];
        currentBlock = -1;
        nextEntry = valuesPerBlock;
    }

    /// <summary>
    /// Appends a copy of the given {@link BytesRef} to this {@link BytesRefArray}.
    /// </summary>
    /// <param name = "bytes">the bytes to append</param>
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
    /// Returns the <i>n'th</i> element of this {@link FixedLengthBytesRefArray}
    /// </summary>
    /// <param name = "spare">a spare {@link BytesRef} instance. The length of this spare should be equal to the
    ///     fixed length.</param>
    /// <param name = "index">the elements index to retrieve</param>
    /// <returns>the <i>n'th</i> element of this {@link FixedLengthBytesRefArray}</returns>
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
    /// Returns the current size of this {@link FixedLengthBytesRefArray}
    /// </summary>
    /// <returns>the current size of this {@link FixedLengthBytesRefArray}</returns>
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

        private readonly System.Collections.Generic.IComparer<Lucene.Util.BytesRef> comp;
        private readonly FixedLengthBytesRefArray pclass;
        private readonly int[] orderedEntries;
        public AnonymousStringSorter(System.Collections.Generic.IComparer<Lucene.Util.BytesRef> comp, FixedLengthBytesRefArray pclass, int[] orderedEntries) : base(comp)
        {
            this.comp = comp;
            this.pclass = pclass;
            this.orderedEntries = orderedEntries;
            scratchBytes1.length = this.pclass.valueLength;
            scratchBytes2.length = this.pclass.valueLength;
            pivot.length = this.pclass.valueLength;
        }
    }

    /// <summary>
    /// Returns a {@link BytesRefIterator} with point in time semantics. The iterator provides access
    /// to all so far appended {@link BytesRef} instances.
    /// 
    /// <p>The iterator will iterate the byte values in the order specified by the comparator.
    /// 
    /// <p>This is a non-destructive operation.
    /// </summary>
    public BytesRefIterator GetEnumerator(IComparer<BytesRef> comp)
    {
        BytesRef result = new BytesRef();
        result.length = valueLength;
        int size = Size();
        int[] indices = Sort(comp);
        return new AnonymousBytesRefIterator(this, indices, result, size);
    }

    private sealed class AnonymousBytesRefIterator : BytesRefIterator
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