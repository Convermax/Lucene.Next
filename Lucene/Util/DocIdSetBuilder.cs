using Lucene.Index;
using Lucene.Search;
using Lucene.Util.Packed;

namespace Lucene.Util;

/// <summary>
/// <para>
/// A builder of <see cref="DocIdSet"/>s. At first it uses a sparse structure to gather documents, and then
/// upgrades to a non-sparse bit set once enough hits match.
/// </para>
/// <para>
/// To add documents, you first need to call <c>Grow</c> in order to reserve space, and then
/// call <c>BulkAdder.Add(int)</c> on the returned <see cref="Lucene.Util.DocIdSetBuilder.IBulkAdder"/>.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class DocIdSetBuilder
{
    /// <summary>
    /// Utility class to efficiently add many docs in one go.
    /// </summary>
    /// <seealso cref="Lucene.Util.DocIdSetBuilder.Grow"/>
    public interface IBulkAdder
    {
        void Add(int doc);
        void Add(IntsRef docs);
        void Add(DocIdSetIterator iterator);
        void Add(IntsRef docs, int docLowerBoundInclusive);
    }

    private record FixedBitSetAdder(FixedBitSet BitSet) : IBulkAdder
    {
        public virtual void Add(int doc)
        {
            BitSet.Set(doc);
        }

        public virtual void Add(IntsRef docs)
        {
            BitSet.Set(docs.Ints.AsSpan(docs.Offset, docs.Length));
        }

        public virtual void Add(DocIdSetIterator iterator)
        {
            iterator.NextDoc();
            iterator.IntoBitSet(DocIdSetIterator.NoMoreDocs, BitSet, 0);
        }

        public virtual void Add(IntsRef docs, int docLowerBoundInclusive)
        {
            for (int i = docs.Offset, to = docs.Offset + docs.Length; i < to; i++)
            {
                int doc = docs.Ints[i];
                if (doc >= docLowerBoundInclusive)
                {
                    BitSet.Set(doc);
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

    private record BufferAdder(Buffer Buffer) : IBulkAdder
    {
        public virtual void Add(int doc)
        {
            Buffer.array[Buffer.length++] = doc;
        }

        public virtual void Add(IntsRef docs)
        {
            Array.Copy(docs.Ints, docs.Offset, Buffer.array, Buffer.length, docs.Length);
            Buffer.length += docs.Length;
        }

        public virtual void Add(DocIdSetIterator iterator)
        {
            int docID;
            while ((docID = iterator.NextDoc()) != DocIdSetIterator.NoMoreDocs)
            {
                Add(docID);
            }
        }

        public virtual void Add(IntsRef docs, int docLowerBoundInclusive)
        {
            int index = Buffer.length;
            for (int i = docs.Offset, to = docs.Offset + docs.Length; i < to; i++)
            {
                int doc = docs.Ints[i];
                if (doc >= docLowerBoundInclusive)
                {
                    Buffer.array[index++] = doc;
                }
            }

            Buffer.length = index;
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
    private IBulkAdder adder;
    private int[] docsOfStream;
    /// <summary>
    /// Create a builder that can contain doc IDs between <c>0</c> and <c>maxDoc</c>.
    /// </summary>
    public DocIdSetBuilder(int maxDoc) : this(maxDoc, -1, -1)
    {
    }

    /// <summary>
    /// Create a <see cref="Lucene.Util.DocIdSetBuilder"/> instance that is optimized for accumulating docs that match
    /// the given <see cref="Terms"/>.
    /// </summary>
    public DocIdSetBuilder(int maxDoc, Terms terms) : this(maxDoc, terms.DocCount, terms.SumDocFreq)
    {
    }

    /// <summary>
    /// Create a <see cref="Lucene.Util.DocIdSetBuilder"/> instance that is optimized for accumulating docs that match
    /// the given <see cref="PointValues"/>.
    /// </summary>
    public DocIdSetBuilder(int maxDoc, PointValues values) : this(maxDoc, values.DocCount, values.Count)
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
            this.numValuesPerDoc = (double)valueCount / docCount;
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
    /// Add the content of the provided <see cref="DocIdSetIterator"/> to this builder. NOTE: if you need to
    /// build a <see cref="DocIdSet"/> out of a single <see cref="DocIdSetIterator"/>, you should rather use <see cref="Lucene.Util.RoaringDocIdSet.Builder"/>.
    /// </summary>
    public void Add(DocIdSetIterator iter)
    {
        int cost = (int)Math.Min(int.MaxValue, iter.Cost);
        IBulkAdder adder = Grow(cost);
        if (bitSet != null)
        {
            bitSet.Or(iter);
            return;
        }

        for (int i = 0; i < cost; ++i)
        {
            int doc = iter.NextDoc();
            if (doc == DocIdSetIterator.NoMoreDocs)
            {
                return;
            }

            adder.Add(doc);
        }

        for (int doc = iter.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = iter.NextDoc())
        {
            Grow(1).Add(doc);
        }
    }

    /// <summary>
    /// Adds the documents that a stream has left. In Java a collector adds them one by one.
    /// </summary>
    /// <returns>how many there were</returns>
    internal int Add(DocIdStream stream)
    {
        int count = 0;
        while (stream.MayHaveRemaining())
        {
            if (bitSet != null && stream.Fork() is { } fork)
            {
                int left = fork.Count();
                if (left > 0)
                {
                    stream.IntoBitSet(DocIdSetIterator.NoMoreDocs, bitSet, 0);
                }

                counter += left;
                return count + left;
            }

            docsOfStream ??= new int[512];
            int size = stream.IntoArray(docsOfStream);
            if (size > 0)
            {
                Grow(size).Add(new IntsRef(docsOfStream, 0, size));
                count += size;
            }
        }

        return count;
    }

    /// <summary>
    /// Reserve space and return a <see cref="IBulkAdder"/> object that can be used to add up to <c>numDocs</c> documents.
    /// </summary>
    public IBulkAdder Grow(int numDocs)
    {
        if (bitSet == null)
        {
            if ((long)totalAllocated + numDocs <= threshold)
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
    /// Build a <see cref="DocIdSet"/> from the accumulated doc IDs.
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
                    if (Asserts.Enabled && !NoDups(concatenated.array, concatenated.length))
                        throw new InvalidOperationException("NoDups(concatenated.array,concatenated.length)");
                    l = concatenated.length;
                }

                if (Asserts.Enabled && !(l <= concatenated.length))
                    throw new InvalidOperationException("l<=concatenated.length");
                concatenated.array[l] = DocIdSetIterator.NoMoreDocs;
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
