using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Util;
public class RoaringDocIdSet : DocIdSet
{
    // Number of documents in a block
    private static readonly int BLOCK_SIZE = 1 << 16;
    // The maximum length for an array, beyond that point we switch to a bitset
    private static readonly int MAX_ARRAY_LENGTH = 1 << 12;
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(RoaringDocIdSet));
    /// <summary>
    /// A builder of {@link RoaringDocIdSet}s.
    /// </summary>
    public class Builder
    {
        private readonly int maxDoc;
        private readonly DocIdSet[] sets;
        private int cardinality;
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
            if (!(currentBlockCardinality <= BLOCK_SIZE))
                Debug.Fail("currentBlockCardinality<=BLOCK_SIZE");
            if (currentBlockCardinality <= MAX_ARRAY_LENGTH)
            {
                // Use sparse encoding
                if (!(denseBuffer == null))
                    Debug.Fail("denseBuffer==null");
                if (currentBlockCardinality > 0)
                {
                    sets[currentBlock] = new ShortArrayDocIdSet(ArrayUtil.CopyOfSubArray(buffer, 0, currentBlockCardinality));
                }
            }
            else
            {
                if (!(denseBuffer != null))
                    Debug.Fail("denseBuffer!=null");
                if (!(denseBuffer.Cardinality() == currentBlockCardinality))
                    Debug.Fail("denseBuffer.Cardinality()==currentBlockCardinality");
                if (denseBuffer.Length() == BLOCK_SIZE && BLOCK_SIZE - currentBlockCardinality < MAX_ARRAY_LENGTH)
                {
                    // Doc ids are very dense, inverse the encoding
                    short[] excludedDocs = new short[BLOCK_SIZE - currentBlockCardinality];
                    denseBuffer.Flip(0, denseBuffer.Length());
                    int excludedDoc = -1;
                    for (int i = 0; i < excludedDocs.Length; ++i)
                    {
                        excludedDoc = denseBuffer.NextSetBit(excludedDoc + 1);
                        if (!(excludedDoc != DocIdSetIterator.NO_MORE_DOCS))
                            Debug.Fail("excludedDoc!=DocIdSetIterator.NO_MORE_DOCS");
                        excludedDocs[i] = (short)(excludedDoc);
                    }

                    if (!(excludedDoc + 1 == denseBuffer.Length() || denseBuffer.NextSetBit(excludedDoc + 1) == DocIdSetIterator.NO_MORE_DOCS))
                        Debug.Fail("excludedDoc+1==denseBuffer.Length()||denseBuffer.NextSetBit(excludedDoc+1)==DocIdSetIterator.NO_MORE_DOCS");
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
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder Add(int docId)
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
            }

            if (currentBlockCardinality < MAX_ARRAY_LENGTH)
            {
                buffer[currentBlockCardinality] = (short)(docId);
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

                denseBuffer.Set(docId & 0xFFFF);
            }

            lastDocId = docId;
            currentBlockCardinality += 1;
            return this;
        }

        /// <summary>
        /// Add the content of the provided {@link DocIdSetIterator}.
        /// </summary>
        public virtual Org.Apache.Lucene.Search.BooleanQuery.Builder Add(DocIdSetIterator disi)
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

    /// <summary>
    /// {@link DocIdSet} implementation that can store documents up to 2^16-1 in a short[].
    /// </summary>
    private class ShortArrayDocIdSet : DocIdSet
    {
        private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(ShortArrayDocIdSet));
        private readonly short[] docIDs;
        private ShortArrayDocIdSet(short[] docIDs)
        {
            this.docIDs = docIDs;
        }

        public override long RamBytesUsed()
        {
            return BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(docIDs);
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return new AnonymousDocIdSetIterator(this);
        }

        private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
        {
            // this is the index of the current document in the array
            internal int i = -1;
            internal int doc = -1;
            private int DocId(int i)
            {
                return this.pclass.docIDs[i] & 0xFFFF;
            }

            public override int NextDoc()
            {
                if (++i >= this.pclass.docIDs.length)
                {
                    return doc = NO_MORE_DOCS;
                }

                return doc = DocId(i);
            }

            public override int DocID()
            {
                return doc;
            }

            public override long Cost()
            {
                return this.pclass.docIDs.length;
            }

            public override int Advance(int target)
            {
                // binary search
                int lo = i + 1;
                int hi = this.pclass.docIDs.length - 1;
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

                if (lo == this.pclass.docIDs.length)
                {
                    i = this.pclass.docIDs.length;
                    return doc = NO_MORE_DOCS;
                }
                else
                {
                    i = lo;
                    return doc = DocId(i);
                }
            }

            private readonly ShortArrayDocIdSet pclass;
            public AnonymousDocIdSetIterator(ShortArrayDocIdSet pclass)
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

        return new IEnumerator();
    }

    private class Iterator : DocIdSetIterator
    {
        internal int block;
        internal DocIdSetIterator sub;
        internal int doc;
        internal Iterator()
        {
            doc = -1;
            block = -1;
            sub = DocIdSetIterator.Empty();
        }

        public override int DocID()
        {
            return doc;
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
                if (block >= this.pclass.docIdSets.length)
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
                if (block >= this.pclass.docIdSets.length)
                {
                    sub = null;
                    return doc = NO_MORE_DOCS;
                }
                else if (this.pclass.docIdSets[block] != null)
                {
                    sub = this.pclass.docIdSets[block].GetEnumerator();
                    int subNext = sub.NextDoc();
                    if (!(subNext != NO_MORE_DOCS))
                        Debug.Fail("subNext!=NO_MORE_DOCS");
                    return doc = (block << 16) | subNext;
                }
            }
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