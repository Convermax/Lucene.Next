using Lucene.Search;

namespace Lucene.Util;

/// <summary>
/// <para>
/// <see cref="DocIdSet"/> implementation inspired from http://roaringbitmap.org/
/// </para>
/// <para>
/// The space is divided into blocks of 2^16 bits and each block is encoded independently. In each
/// block, if less than 2^12 bits are set, then documents are simply stored in a short[]. If more
/// than 2^16-2^12 bits are set, then the inverse of the set is encoded in a simple short[].
/// Otherwise a <see cref="FixedBitSet"/> is used.
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class RoaringDocIdSet : DocIdSet
{
    // Number of documents in a block
    private static readonly int BLOCK_SIZE = 1 << 16;
    // The maximum length for an array, beyond that point we switch to a bitset
    private static readonly int MAX_ARRAY_LENGTH = 1 << 12;
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(RoaringDocIdSet));
    /// <summary>
    /// A builder of <see cref="RoaringDocIdSet"/>s.
    /// </summary>
    public class Builder
    {
        private readonly int maxDoc;
        private readonly DocIdSet[] sets;
        private int cardinality;
        private int firstDocId;
        private int lastDocId;
        private int currentBlock;
        private int currentBlockCardinality;
        // We start by filling the buffer and when it's full we copy the content of
        // the buffer to the FixedBitSet and put further documents in that bitset
        private readonly short[] buffer;
        private FixedBitSet denseBuffer;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public Builder(int maxDoc)
        {
            this.maxDoc = maxDoc;
            sets = new DocIdSet[(maxDoc + (1 << 16) - 1) >>> 16];
            lastDocId = -1;
            currentBlock = -1;
            buffer = new short[MAX_ARRAY_LENGTH];
        }

        private void Flush()
        {
            if (Asserts.Enabled && !(currentBlockCardinality <= BLOCK_SIZE))
                throw new InvalidOperationException("currentBlockCardinality<=BLOCK_SIZE");
            if (currentBlockCardinality == BLOCK_SIZE)
            {
                // all docs in the block
                sets[currentBlock] = AllDocIdSet.INSTANCE;
            }
            else if (currentBlockCardinality > 0 && currentBlockCardinality == lastDocId - firstDocId + 1)
            {
                // doc ids are continuous, use range encoding. Even for a unique value it uses less heap.
                sets[currentBlock] = new RangeDocIdSet((short)firstDocId, (short)lastDocId);
            }
            else if (currentBlockCardinality <= MAX_ARRAY_LENGTH)
            {
                // Use sparse encoding
                if (Asserts.Enabled && !(denseBuffer == null))
                    throw new InvalidOperationException("denseBuffer==null");
                if (currentBlockCardinality > 0)
                {
                    sets[currentBlock] = new ShortArrayDocIdSet(ArrayUtil.CopyOfSubArray(buffer, 0, currentBlockCardinality));
                }
            }
            else
            {
                if (Asserts.Enabled && !(denseBuffer != null))
                    throw new InvalidOperationException("denseBuffer!=null");
                if (Asserts.Enabled && !(denseBuffer.Cardinality() == currentBlockCardinality))
                    throw new InvalidOperationException("denseBuffer.Cardinality()==currentBlockCardinality");
                if (denseBuffer.Length() == BLOCK_SIZE && BLOCK_SIZE - currentBlockCardinality < MAX_ARRAY_LENGTH)
                {
                    // Doc ids are very dense, inverse the encoding
                    short[] excludedDocs = new short[BLOCK_SIZE - currentBlockCardinality];
                    denseBuffer.Flip(0, denseBuffer.Length());
                    int excludedDoc = -1;
                    for (int i = 0; i < excludedDocs.Length; ++i)
                    {
                        excludedDoc = denseBuffer.NextSetBit(excludedDoc + 1);
                        if (Asserts.Enabled && !(excludedDoc != DocIdSetIterator.NO_MORE_DOCS))
                            throw new InvalidOperationException("excludedDoc!=DocIdSetIterator.NO_MORE_DOCS");
                        excludedDocs[i] = (short)excludedDoc;
                    }

                    if (Asserts.Enabled && !(excludedDoc + 1 == denseBuffer.Length() || denseBuffer.NextSetBit(excludedDoc + 1) == DocIdSetIterator.NO_MORE_DOCS))
                        throw new InvalidOperationException("excludedDoc+1==denseBuffer.Length()||denseBuffer.NextSetBit(excludedDoc+1)==DocIdSetIterator.NO_MORE_DOCS");
                    sets[currentBlock] = new NotDocIdSet(BLOCK_SIZE, new ShortArrayDocIdSet(excludedDocs));
                }
                else
                {
                    // Neither sparse nor super dense, use a fixed bit set
                    sets[currentBlock] = new BitDocIdSet(denseBuffer, currentBlockCardinality);
                }

                denseBuffer = null;
            }

            cardinality += currentBlockCardinality;
            denseBuffer = null;
            currentBlockCardinality = 0;
        }

        /// <summary>
        /// Add a new doc-id to this builder. NOTE: doc ids must be added in order.
        /// </summary>
        public virtual Builder Add(int docId)
        {
            if (docId <= lastDocId)
            {
                throw new ArgumentException("Doc ids must be added in-order, got " + docId + " which is <= lastDocID=" + lastDocId);
            }

            int block = docId >>> 16;
            if (block != currentBlock)
            {
                // we went to a different block, let's flush what we buffered and start from fresh
                Flush();
                currentBlock = block;
                firstDocId = docId;
            }

            AppendDocInCurrentBlock(docId, block);
            return this;
        }

        /// <summary>
        /// Add a contiguous half-open range <c>[min, max)</c> of doc ids. Doc ids must remain in
        /// non-decreasing order relative to prior <see cref="Add(int)"/> calls; <c>min</c> must be strictly
        /// greater than the last document added (if any). Equivalent to calling <see cref="Add(int)"/> for
        /// each <c>min &lt;= doc &lt; max</c>, but uses a more efficient implementation for dense ranges.
        /// </summary>
        /// <param name="min">inclusive lower bound (must be <c>&gt;= 0</c>)</param>
        /// <param name="max">exclusive upper bound</param>
        /// <exception cref="ArgumentException">if <c>min &gt; max</c>, if <c>min &lt;= lastDocId</c>, or if
        ///     <c>max</c> exceeds maxDoc</exception>
        public virtual Builder Add(int min, int max)
        {
            if (min > max)
            {
                throw new ArgumentException("min must be <= max, got min=" + min + " max=" + max);
            }

            if (min == max)
            {
                return this;
            }

            if (min <= lastDocId)
            {
                throw new ArgumentException("Doc ids must be added in-order, got range starting at " + min + " which is <= lastDocID=" + lastDocId);
            }

            if (max > maxDoc)
            {
                throw new ArgumentException("max must be <= maxDoc (" + maxDoc + "), got max=" + max);
            }

            int doc = min;
            while (doc < max)
            {
                int block = doc >>> 16;
                int blockEnd = Math.Min(max, (block + 1) << 16);
                if (block != currentBlock)
                {
                    Flush();
                    currentBlock = block;
                    firstDocId = doc;
                }

                AppendRangeInCurrentBlock(doc, blockEnd, block);
                doc = blockEnd;
            }

            return this;
        }

        private void AppendDocInCurrentBlock(int docId, int block)
        {
            if (Asserts.Enabled && !(docId >= firstDocId))
                throw new InvalidOperationException("docId>=firstDocId");
            if (currentBlockCardinality < MAX_ARRAY_LENGTH)
            {
                buffer[currentBlockCardinality] = (short)docId;
            }
            else
            {
                if (denseBuffer == null)
                {
                    // the buffer is full, let's move to a fixed bit set
                    int numBits = Math.Min(1 << 16, maxDoc - (block << 16));
                    denseBuffer = new FixedBitSet(numBits);
                    foreach (short doc in buffer)
                    {
                        denseBuffer.Set(doc & 0xFFFF);
                    }
                }

                denseBuffer.Set(docId - (block << 16));
            }

            lastDocId = docId;
            currentBlockCardinality += 1;
        }

        private void AppendRangeInCurrentBlock(int fromDoc, int toDocExclusive, int block)
        {
            if (Asserts.Enabled && !(fromDoc >= firstDocId))
                throw new InvalidOperationException("fromDoc>=firstDocId");
            if (Asserts.Enabled && !((fromDoc >>> 16) == block))
                throw new InvalidOperationException("(fromDoc>>>16)==block");
            if (Asserts.Enabled && !((toDocExclusive >>> 16) == block || toDocExclusive == (block + 1) << 16))
                throw new InvalidOperationException("(toDocExclusive>>>16)==block||toDocExclusive==(block+1)<<16");
            if (Asserts.Enabled && !(fromDoc < toDocExclusive))
                throw new InvalidOperationException("fromDoc<toDocExclusive");
            int span = toDocExclusive - fromDoc;
            if (currentBlockCardinality + span <= MAX_ARRAY_LENGTH)
            {
                for (int d = fromDoc; d < toDocExclusive; d++)
                {
                    buffer[currentBlockCardinality++] = (short)d;
                }

                lastDocId = toDocExclusive - 1;
            }
            else
            {
                int offset = block << 16;
                if (denseBuffer == null)
                {
                    int numBits = Math.Min(1 << 16, maxDoc - offset);
                    denseBuffer = new FixedBitSet(numBits);
                    for (int i = 0; i < currentBlockCardinality; i++)
                    {
                        denseBuffer.Set(buffer[i] & 0xFFFF);
                    }
                }

                denseBuffer.Set(fromDoc - offset, toDocExclusive - offset);
                lastDocId = toDocExclusive - 1;
                currentBlockCardinality += span;
            }
        }

        /// <summary>
        /// Add the content of the provided <see cref="DocIdSetIterator"/>.
        /// </summary>
        public virtual Builder Add(DocIdSetIterator disi)
        {
            for (int doc = disi.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = disi.NextDoc())
            {
                Add(doc);
            }

            return this;
        }

        /// <summary>
        /// Build an instance.
        /// </summary>
        public virtual RoaringDocIdSet Build()
        {
            Flush();
            return new RoaringDocIdSet(sets, cardinality);
        }
    }

    private class AllDocIdSet : DocIdSet
    {
        internal static readonly AllDocIdSet INSTANCE = new AllDocIdSet();
        private AllDocIdSet()
        {
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return DocIdSetIterator.Range(0, BLOCK_SIZE);
        }

        public override long RamBytesUsed()
        {
            // we use a static instance
            return 0;
        }
    }

    private class RangeDocIdSet : DocIdSet
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(RangeDocIdSet));
        internal readonly short minDocId;
        internal readonly short maxDocId;
        internal RangeDocIdSet(short minDocId, short maxDocId)
        {
            this.minDocId = minDocId;
            this.maxDocId = maxDocId;
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return DocIdSetIterator.Range(minDocId & 0xFFFF, (maxDocId & 0xFFFF) + 1);
        }

        public override long RamBytesUsed()
        {
            return BASE_RAM_BYTES_USED;
        }
    }

    /// <summary>
    /// <see cref="DocIdSet"/> implementation that can store documents up to 2^16-1 in a short[].
    /// </summary>
    private class ShortArrayDocIdSet : DocIdSet
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(ShortArrayDocIdSet));
        private readonly short[] docIDs;
        internal ShortArrayDocIdSet(short[] docIDs)
        {
            this.docIDs = docIDs;
        }

        public override long RamBytesUsed()
        {
            return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(docIDs);
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return new AnonymousAbstractDocIdSetIterator(this);
        }

        private sealed class AnonymousAbstractDocIdSetIterator : AbstractDocIdSetIterator
        {
            // this is the index of the current document in the array
            internal int i = -1;
            private int DocId(int i)
            {
                return this.pclass.docIDs[i] & 0xFFFF;
            }

            public override int NextDoc()
            {
                if (++i >= this.pclass.docIDs.Length)
                {
                    return doc = NO_MORE_DOCS;
                }

                return doc = DocId(i);
            }

            public override long Cost()
            {
                return this.pclass.docIDs.Length;
            }

            public override int Advance(int target)
            {
                // binary search
                int lo = i + 1;
                int hi = this.pclass.docIDs.Length - 1;
                while (lo <= hi)
                {
                    int mid = (lo + hi) >>> 1;
                    int midDoc = DocId(mid);
                    if (midDoc < target)
                    {
                        lo = mid + 1;
                    }
                    else
                    {
                        hi = mid - 1;
                    }
                }

                if (lo == this.pclass.docIDs.Length)
                {
                    i = this.pclass.docIDs.Length;
                    return doc = NO_MORE_DOCS;
                }
                else
                {
                    i = lo;
                    return doc = DocId(i);
                }
            }

            public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
            {
                if (doc >= upTo)
                {
                    return;
                }

                int from = i;
                Advance(upTo);
                int to = i;
                for (int i = from; i < to; ++i)
                {
                    bitSet.Set(DocId(i) - offset);
                }
            }

            public override int DocIDRunEnd()
            {
                int runEnd = doc + 1;
                int j = i + 1;
                while (j < this.pclass.docIDs.Length && (this.pclass.docIDs[j] & 0xFFFF) == runEnd)
                {
                    runEnd++;
                    j++;
                }

                return runEnd;
            }

            private readonly ShortArrayDocIdSet pclass;
            public AnonymousAbstractDocIdSetIterator(ShortArrayDocIdSet pclass)
            {
                this.pclass = pclass;
            }
        }
    }

    private readonly DocIdSet[] docIdSets;
    private readonly int cardinality;
    private readonly long ramBytesUsed;
    private RoaringDocIdSet(DocIdSet[] docIdSets, int cardinality)
    {
        this.docIdSets = docIdSets;
        long ramBytesUsed = BASE_RAM_BYTES_USED + RamUsageEstimator.ShallowSizeOf(docIdSets);
        foreach (DocIdSet set in this.docIdSets)
        {
            if (set != null)
            {
                ramBytesUsed += set.RamBytesUsed();
            }
        }

        this.ramBytesUsed = ramBytesUsed;
        this.cardinality = cardinality;
    }

    public override long RamBytesUsed()
    {
        return ramBytesUsed;
    }

    public override DocIdSetIterator GetEnumerator()
    {
        if (cardinality == 0)
        {
            return null;
        }

        return new Iterator(this);
    }

    private class Iterator : AbstractDocIdSetIterator
    {
        internal int block;
        internal DocIdSetIterator sub;
        internal Iterator(RoaringDocIdSet pclass)
        {
            block = -1;
            sub = DocIdSetIterator.Empty();
            this.pclass = pclass;
        }

        public override int NextDoc()
        {
            int subNext = sub.NextDoc();
            if (subNext == NO_MORE_DOCS)
            {
                return FirstDocFromNextBlock();
            }

            return doc = (block << 16) | subNext;
        }

        public override int Advance(int target)
        {
            int targetBlock = target >>> 16;
            if (targetBlock != block)
            {
                block = targetBlock;
                if (block >= this.pclass.docIdSets.Length)
                {
                    sub = null;
                    return doc = NO_MORE_DOCS;
                }

                if (this.pclass.docIdSets[block] == null)
                {
                    return FirstDocFromNextBlock();
                }

                sub = this.pclass.docIdSets[block].GetEnumerator();
            }

            int subNext = sub.Advance(target & 0xFFFF);
            if (subNext == NO_MORE_DOCS)
            {
                return FirstDocFromNextBlock();
            }

            return doc = (block << 16) | subNext;
        }

        private int FirstDocFromNextBlock()
        {
            while (true)
            {
                block += 1;
                if (block >= this.pclass.docIdSets.Length)
                {
                    sub = null;
                    return doc = NO_MORE_DOCS;
                }
                else if (this.pclass.docIdSets[block] != null)
                {
                    sub = this.pclass.docIdSets[block].GetEnumerator();
                    int subNext = sub.NextDoc();
                    if (Asserts.Enabled && !(subNext != NO_MORE_DOCS))
                        throw new InvalidOperationException("subNext!=NO_MORE_DOCS");
                    return doc = (block << 16) | subNext;
                }
            }
        }

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            for (; ; )
            {
                if (doc == NO_MORE_DOCS)
                {
                    break;
                }

                int subUpto = upTo - (block << 16);
                if (subUpto < 0)
                {
                    break;
                }

                int subOffset = offset - (block << 16);
                sub.IntoBitSet(subUpto, bitSet, subOffset);
                if (sub.DocID() == NO_MORE_DOCS)
                {
                    if (FirstDocFromNextBlock() == NO_MORE_DOCS)
                    {
                        break;
                    }
                }
                else
                {
                    doc = (block << 16) | sub.DocID();
                    break;
                }
            }
        }

        public override int DocIDRunEnd()
        {
            if (Asserts.Enabled && !(doc != NO_MORE_DOCS && sub != null))
                throw new InvalidOperationException("doc!=NO_MORE_DOCS&&sub!=null");
            int b = block;
            long globalEnd = ((long)b << 16) + (long)sub.DocIDRunEnd();
            // Merge with the next block when the sub-run ends exactly on a 64K boundary and the next
            // block's first doc is the immediate successor (local doc 0).
            while (globalEnd == ((long)(b + 1) << 16) && globalEnd < (long)int.MaxValue)
            {
                int nb = b + 1;
                if (nb >= this.pclass.docIdSets.Length || this.pclass.docIdSets[nb] == null)
                {
                    break;
                }

                DocIdSetIterator nextIt = this.pclass.docIdSets[nb].GetEnumerator();
                int first = nextIt.NextDoc();
                if (first != 0)
                {
                    break;
                }

                b = nb;
                globalEnd = ((long)b << 16) + (long)nextIt.DocIDRunEnd();
            }

            return globalEnd >= int.MaxValue ? int.MaxValue : (int)globalEnd;
        }

        public override long Cost()
        {
            return this.pclass.cardinality;
        }

        private readonly RoaringDocIdSet pclass;
    }

    /// <summary>
    /// Return the exact number of documents that are contained in this set.
    /// </summary>
    public virtual int Cardinality()
    {
        return cardinality;
    }

    public override string ToString()
    {
        return "RoaringDocIdSet(cardinality=" + cardinality + ")";
    }
}
