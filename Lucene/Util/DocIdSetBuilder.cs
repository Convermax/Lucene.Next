using Lucene.Index;
using Lucene.Search;
using Lucene.Util.Packed;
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
public sealed class DocIdSetBuilder
{
    /// <summary>
    /// Utility class to efficiently add many docs in one go.
    /// </summary>
    /// <remarks>@seeDocIdSetBuilder#grow</remarks>
    public interface BulkAdder
    {
        void Add(int doc);
        void Add(IntsRef docs);
        void Add(DocIdSetIterator iterator);
        void Add(IntsRef docs, int docLowerBoundInclusive);
    }

    private record FixedBitSetAdder(FixedBitSet bitSet) : BulkAdder
    {
        public virtual void Add(int doc)
        {
            bitSet.Set(doc);
        }

        public virtual void Add(IntsRef docs)
        {
            for (int i = docs.offset, to = docs.offset + docs.length; i < to; i++)
            {
                bitSet.Set(docs.ints[i]);
            }
        }

        public virtual void Add(DocIdSetIterator iterator)
        {
            iterator.NextDoc();
            iterator.IntoBitSet(DocIdSetIterator.NO_MORE_DOCS, bitSet, 0);
        }

        public virtual void Add(IntsRef docs, int docLowerBoundInclusive)
        {
            for (int i = docs.offset, to = docs.offset + docs.length; i < to; i++)
            {
                int doc = docs.ints[i];
                if (doc >= docLowerBoundInclusive)
                {
                    bitSet.Set(doc);
                }
            }
        }
    }

    private class Buffer
    {
        internal int[] array;
        internal int length;
        internal Buffer(int length)
        {
            this.array = new int[length];
            this.length = 0;
        }

        internal Buffer(int[] array, int length)
        {
            this.array = array;
            this.length = length;
        }
    }

    private record BufferAdder(Buffer buffer) : BulkAdder
    {
        public virtual void Add(int doc)
        {
            buffer.array[buffer.length++] = doc;
        }

        public virtual void Add(IntsRef docs)
        {
            Array.Copy(docs.ints, docs.offset, buffer.array, buffer.length, docs.length);
            buffer.length += docs.length;
        }

        public virtual void Add(DocIdSetIterator iterator)
        {
            int docID;
            while ((docID = iterator.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                Add(docID);
            }
        }

        public virtual void Add(IntsRef docs, int docLowerBoundInclusive)
        {
            int index = buffer.length;
            for (int i = docs.offset, to = docs.offset + docs.length; i < to; i++)
            {
                int doc = docs.ints[i];
                if (doc >= docLowerBoundInclusive)
                {
                    buffer.array[index++] = doc;
                }
            }

            buffer.length = index;
        }
    }

    private readonly int maxDoc;
    private readonly int threshold;
    // pkg-private for testing
    internal readonly bool multivalued;
    internal readonly double numValuesPerDoc;
    private IList<Buffer> buffers = new List<Buffer>();
    // accumulated size of the allocated buffers
    private int totalAllocated;
    private FixedBitSet bitSet;
    private long counter = -1;
    private BulkAdder adder;
    /// <summary>
    /// Create a builder that can contain doc IDs between {@code 0} and {@code maxDoc}.
    /// </summary>
    public DocIdSetBuilder(int maxDoc) : this(maxDoc, -1, -1)
    {
    }

    /// <summary>
    /// Create a {@link DocIdSetBuilder} instance that is optimized for accumulating docs that match
    /// the given {@link Terms}.
    /// </summary>
    public DocIdSetBuilder(int maxDoc, Terms terms) : this(maxDoc, terms.GetDocCount(), terms.GetSumDocFreq())
    {
    }

    /// <summary>
    /// Create a {@link DocIdSetBuilder} instance that is optimized for accumulating docs that match
    /// the given {@link PointValues}.
    /// </summary>
    public DocIdSetBuilder(int maxDoc, PointValues values) : this(maxDoc, values.GetDocCount(), values.Size())
    {
    }

    internal DocIdSetBuilder(int maxDoc, int docCount, long valueCount)
    {
        this.maxDoc = maxDoc;
        this.multivalued = docCount < 0 || docCount != valueCount;
        if (docCount <= 0 || valueCount < 0)
        {
            // assume one value per doc, this means the cost will be overestimated
            // if the docs are actually multi-valued
            this.numValuesPerDoc = 1;
        }
        else
        {
            // otherwise compute from index stats
            this.numValuesPerDoc = (double)(valueCount) / docCount;
        }

        if (Asserts.Enabled && !(numValuesPerDoc >= 1))
            throw new InvalidOperationException("valueCount=" + valueCount + " docCount=" + docCount);
        // For ridiculously small sets, we'll just use a sorted int[]
        // maxDoc >>> 7 is a good value if you want to save memory, lower values
        // such as maxDoc >>> 11 should provide faster building but at the expense
        // of using a full bitset even for quite sparse data
        this.threshold = maxDoc >>> 7;
        this.bitSet = null;
    }

    /// <summary>
    /// Add the content of the provided {@link DocIdSetIterator} to this builder. NOTE: if you need to
    /// build a {@link DocIdSet} out of a single {@link DocIdSetIterator}, you should rather use {@link
    /// RoaringDocIdSet.Builder}.
    /// </summary>
    public void Add(DocIdSetIterator iter)
    {
        int cost = (int)(Math.Min(int.MaxValue, iter.Cost()));
        BulkAdder adder = Grow(cost);
        if (bitSet != null)
        {
            bitSet.Or(iter);
            return;
        }

        for (int i = 0; i < cost; ++i)
        {
            int doc = iter.NextDoc();
            if (doc == DocIdSetIterator.NO_MORE_DOCS)
            {
                return;
            }

            adder.Add(doc);
        }

        for (int doc = iter.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = iter.NextDoc())
        {
            Grow(1).Add(doc);
        }
    }

    /// <summary>
    /// Reserve space and return a {@link BulkAdder} object that can be used to add up to {@code
    /// numDocs} documents.
    /// </summary>
    public BulkAdder Grow(int numDocs)
    {
        if (bitSet == null)
        {
            if ((long)(totalAllocated) + numDocs <= threshold)
            {
                EnsureBufferCapacity(numDocs);
            }
            else
            {
                UpgradeToBitSet();
                counter += numDocs;
            }
        }
        else
        {
            counter += numDocs;
        }

        return adder;
    }

    /// <summary>
    /// If the builder is still in buffer (sparse) mode and this hint indicates the total number of
    /// docs will exceed the threshold above which a FixedBitSet is preferred, eagerly upgrade to
    /// FixedBitSet.
    /// </summary>
    public void ExpectMore(long expectedDocs)
    {
        if (bitSet != null || expectedDocs <= 0)
        {
            return;
        }

        if ((long)totalAllocated + expectedDocs > threshold)
        {
            UpgradeToBitSet();
        }
    }

    private void EnsureBufferCapacity(int numDocs)
    {
        if (buffers.IsEmpty())
        {
            AddBuffer(AdditionalCapacity(numDocs));
            return;
        }

        Buffer current = buffers[buffers.Count - 1];
        if (current.array.Length - current.length >= numDocs)
        {
            // current buffer is large enough
            return;
        }

        if (current.length < current.array.Length - (current.array.Length >>> 3))
        {
            // current buffer is less than 7/8 full, resize rather than waste space
            GrowBuffer(current, AdditionalCapacity(numDocs));
        }
        else
        {
            AddBuffer(AdditionalCapacity(numDocs));
        }
    }

    private int AdditionalCapacity(int numDocs)
    {
        // exponential growth: the new array has a size equal to the sum of what
        // has been allocated so far
        int c = totalAllocated;
        // but is also >= numDocs + 1 so that we can store the next batch of docs
        // (plus an empty slot so that we are more likely to reuse the array in build())
        c = Math.Max(numDocs + 1, c);
        // avoid cold starts
        c = Math.Max(32, c);
        // do not go beyond the threshold
        c = Math.Min(threshold - totalAllocated, c);
        return c;
    }

    private Buffer AddBuffer(int len)
    {
        Buffer buffer = new Buffer(len);
        buffers.Add(buffer);
        adder = new BufferAdder(buffer);
        totalAllocated += buffer.array.Length;
        return buffer;
    }

    private void GrowBuffer(Buffer buffer, int additionalCapacity)
    {
        buffer.array = ArrayUtil.GrowExact(buffer.array, buffer.array.Length + additionalCapacity);
        totalAllocated += additionalCapacity;
    }

    private void UpgradeToBitSet()
    {
        if (Asserts.Enabled && !(this.bitSet == null))
            throw new InvalidOperationException("bitSet==null");
        FixedBitSet bitSet = new FixedBitSet(maxDoc);
        long counter = 0;
        foreach (Buffer buffer in buffers)
        {
            int[] array = buffer.array;
            int length = buffer.length;
            counter += length;
            for (int i = 0; i < length; ++i)
            {
                bitSet.Set(array[i]);
            }
        }

        this.bitSet = bitSet;
        this.counter = counter;
        this.buffers = null;
        this.adder = new FixedBitSetAdder(bitSet);
    }

    /// <summary>
    /// Build a {@link DocIdSet} from the accumulated doc IDs.
    /// </summary>
    public DocIdSet Build()
    {
        try
        {
            if (bitSet != null)
            {
                if (Asserts.Enabled && !(counter >= 0))
                    throw new InvalidOperationException("counter>=0");
                long cost = (long)MathUtils.Round(counter / numValuesPerDoc);
                return new BitDocIdSet(bitSet, cost);
            }
            else
            {
                Buffer concatenated = Concat(buffers);
                LSBRadixSorter sorter = new LSBRadixSorter();
                sorter.Sort(PackedInts.BitsRequired(maxDoc - 1), concatenated.array, concatenated.length);
                int l;
                if (multivalued)
                {
                    l = Dedup(concatenated.array, concatenated.length);
                }
                else
                {
                    if (Asserts.Enabled && !(NoDups(concatenated.array, concatenated.length)))
                        throw new InvalidOperationException("NoDups(concatenated.array,concatenated.length)");
                    l = concatenated.length;
                }

                if (Asserts.Enabled && !(l <= concatenated.length))
                    throw new InvalidOperationException("l<=concatenated.length");
                concatenated.array[l] = DocIdSetIterator.NO_MORE_DOCS;
                return new IntArrayDocIdSet(concatenated.array, l);
            }
        }
        finally
        {
            this.buffers = null;
            this.bitSet = null;
        }
    }

    /// <summary>
    /// Concatenate the buffers in any order, leaving at least one empty slot in the end NOTE: this
    /// method might reuse one of the arrays
    /// </summary>
    private static Buffer Concat(IList<Buffer> buffers)
    {
        int totalLength = 0;
        Buffer largestBuffer = null;
        foreach (Buffer buffer in buffers)
        {
            totalLength += buffer.length;
            if (largestBuffer == null || buffer.array.Length > largestBuffer.array.Length)
            {
                largestBuffer = buffer;
            }
        }

        if (largestBuffer == null)
        {
            return new Buffer(1);
        }

        int[] docs = largestBuffer.array;
        if (docs.Length < totalLength + 1)
        {
            docs = ArrayUtil.GrowExact(docs, totalLength + 1);
        }

        totalLength = largestBuffer.length;
        foreach (Buffer buffer in buffers)
        {
            if (buffer != largestBuffer)
            {
                Array.Copy(buffer.array, 0, docs, totalLength, buffer.length);
                totalLength += buffer.length;
            }
        }

        return new Buffer(docs, totalLength);
    }

    private static int Dedup(int[] arr, int length)
    {
        if (length == 0)
        {
            return 0;
        }

        int l = 1;
        int previous = arr[0];
        for (int i = 1; i < length; ++i)
        {
            int value = arr[i];
            if (Asserts.Enabled && !(value >= previous))
                throw new InvalidOperationException("value>=previous");
            if (value != previous)
            {
                arr[l++] = value;
                previous = value;
            }
        }

        return l;
    }

    private static bool NoDups(int[] a, int len)
    {
        for (int i = 1; i < len; ++i)
        {
            if (Asserts.Enabled && !(a[i - 1] < a[i]))
                throw new InvalidOperationException("a[i-1]<a[i]");
        }

        return true;
    }
}