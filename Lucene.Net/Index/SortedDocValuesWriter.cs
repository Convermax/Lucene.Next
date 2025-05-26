using static Org.Apache.Lucene.Search.DocIdSetIterator;
using static Org.Apache.Lucene.Util.ByteBlockPool;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
using static Org.Apache.Lucene.Util.BytesRefHash;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Index;
internal class SortedDocValuesWriter : DocValuesWriter<SortedDocValues>
{
    internal readonly BytesRefHash hash;
    private readonly PackedLongValues.Builder pending;
    private readonly DocsWithFieldSet docsWithField;
    private readonly Counter iwBytesUsed;
    // this currently only tracks differences in 'pending'
    private long bytesUsed;
    private readonly FieldInfo fieldInfo;
    private int lastDocID = -1;
    private PackedLongValues finalOrds;
    private int[] finalSortedValues;
    private int[] finalOrdMap;
    public SortedDocValuesWriter(FieldInfo fieldInfo, Counter iwBytesUsed, ByteBlockPool pool)
    {
        this.fieldInfo = fieldInfo;
        this.iwBytesUsed = iwBytesUsed;
        hash = new BytesRefHash(pool, BytesRefHash.DEFAULT_CAPACITY, new Org.Apache.Lucene.Util.BytesRefHash.DirectBytesStartArray(BytesRefHash.DEFAULT_CAPACITY, iwBytesUsed));
        pending = PackedLongValues.DeltaPackedBuilder(PackedInts.COMPACT);
        docsWithField = new DocsWithFieldSet();
        bytesUsed = pending.RamBytesUsed() + docsWithField.RamBytesUsed();
        iwBytesUsed.AddAndGet(bytesUsed);
    }

    public virtual void AddValue(int docID, BytesRef value)
    {
        if (docID <= lastDocID)
        {
            throw new ArgumentException("DocValuesField \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
        }

        if (value == null)
        {
            throw new ArgumentException("field \"" + fieldInfo.name + "\": null value not allowed");
        }

        if (value.length > (BYTE_BLOCK_SIZE - 2))
        {
            throw new ArgumentException("DocValuesField \"" + fieldInfo.name + "\" is too large, must be <= " + (BYTE_BLOCK_SIZE - 2));
        }

        AddOneValue(value);
        docsWithField.Add(docID);
        lastDocID = docID;
    }

    private void AddOneValue(BytesRef value)
    {
        int termID = hash.Add(value);
        if (termID < 0)
        {
            termID = -termID - 1;
        }
        else
        {
            // reserve additional space for each unique value:
            // 1. when indexing, when hash is 50% full, rehash() suddenly needs 2*size ints.
            //    TODO: can this same OOM happen in THPF?
            // 2. when flushing, we need 1 int per value (slot in the ordMap).
            iwBytesUsed.AddAndGet(2 * sizeof(int));
        }

        pending.Add(termID);
        UpdateBytesUsed();
    }

    private void UpdateBytesUsed()
    {
        long newBytesUsed = pending.RamBytesUsed() + docsWithField.RamBytesUsed();
        iwBytesUsed.AddAndGet(newBytesUsed - bytesUsed);
        bytesUsed = newBytesUsed;
    }

    private void Finish()
    {
        if (finalSortedValues == null)
        {
            int valueCount = hash.Count();
            UpdateBytesUsed();
            if (!(finalOrdMap == null && finalOrds == null))
                Debug.Fail("finalOrdMap==null&&finalOrds==null");
            finalSortedValues = hash.Sort();
            finalOrds = pending.Build();
            finalOrdMap = new int[valueCount];
            for (int ord = 0; ord < valueCount; ord++)
            {
                finalOrdMap[finalSortedValues[ord]] = ord;
            }
        }
    }

    internal override SortedDocValues GetDocValues()
    {
        Finish();
        return new BufferedSortedDocValues(hash, finalOrds, finalSortedValues, finalOrdMap, docsWithField.GetEnumerator());
    }

    private static int[] SortDocValues(int maxDoc, Org.Apache.Lucene.Index.Sorter.DocMap sortMap, SortedDocValues oldValues)
    {
        int[] ords = new int[maxDoc];
        DummyArrays.Fill(ords, -1);
        int docID;
        while ((docID = oldValues.NextDoc()) != NO_MORE_DOCS)
        {
            int newDocID = sortMap.OldToNew(docID);
            ords[newDocID] = oldValues.OrdValue();
        }

        return ords;
    }

    public override void Flush(SegmentWriteState state, Org.Apache.Lucene.Index.Sorter.DocMap sortMap, DocValuesConsumer dvConsumer)
    {
        Finish();
        dvConsumer.AddSortedField(fieldInfo, GetDocValuesProducer(fieldInfo, hash, finalOrds, finalSortedValues, finalOrdMap, docsWithField, sortMap));
    }

    internal static DocValuesProducer GetDocValuesProducer(FieldInfo writerFieldInfo, BytesRefHash hash, PackedLongValues ords, int[] sortedValues, int[] ordMap, DocsWithFieldSet docsWithField, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        int[] sorted;
        if (sortMap != null)
        {
            sorted = SortDocValues(sortMap.Count, sortMap, new BufferedSortedDocValues(hash, ords, sortedValues, ordMap, docsWithField.GetEnumerator()));
        }
        else
        {
            sorted = null;
        }

        return new AnonymousEmptyDocValuesProducer(this, writerFieldInfo, ords, sortedValues, ordMap, sorted);
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        public override SortedDocValues GetSorted(FieldInfo fieldInfoIn)
        {
            if (fieldInfoIn != writerFieldInfo)
            {
                throw new ArgumentException("wrong fieldInfo");
            }

            SortedDocValues buf = new BufferedSortedDocValues(this.pclass.hash, ords, sortedValues, ordMap, this.pclass.docsWithField.GetEnumerator());
            if (sorted == null)
            {
                return buf;
            }

            return new SortingSortedDocValues(buf, sorted);
        }

        private readonly SortedDocValuesWriter pclass;
        private readonly FieldInfo writerFieldInfo;
        private readonly PackedLongValues ords;
        private readonly int[] sortedValues;
        private readonly int[] ordMap;
        private readonly int[] sorted;
        public AnonymousEmptyDocValuesProducer(SortedDocValuesWriter pclass, FieldInfo writerFieldInfo, PackedLongValues ords, int[] sortedValues, int[] ordMap, int[] sorted)
        {
            this.pclass = pclass;
            this.writerFieldInfo = writerFieldInfo;
            this.ords = ords;
            this.sortedValues = sortedValues;
            this.ordMap = ordMap;
            this.sorted = sorted;
        }
    }

    internal class BufferedSortedDocValues : SortedDocValues
    {
        internal readonly BytesRefHash hash;
        internal readonly BytesRef scratch = new BytesRef();
        internal readonly int[] sortedValues;
        internal readonly int[] ordMap;
        private int ord;
        internal readonly PackedLongValues.Iterator iter;
        internal readonly DocIdSetIterator docsWithField;
        public BufferedSortedDocValues(BytesRefHash hash, PackedLongValues docToOrd, int[] sortedValues, int[] ordMap, DocIdSetIterator docsWithField)
        {
            this.hash = hash;
            this.sortedValues = sortedValues;
            this.iter = docToOrd.GetEnumerator();
            this.ordMap = ordMap;
            this.docsWithField = docsWithField;
        }

        public override int DocID()
        {
            return docsWithField.DocID();
        }

        public override int NextDoc()
        {
            int docID = docsWithField.NextDoc();
            if (docID != NO_MORE_DOCS)
            {
                ord = Math.ToIntExact(iter.Next());
                ord = ordMap[ord];
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            return docsWithField.Cost();
        }

        public override int OrdValue()
        {
            return ord;
        }

        public override BytesRef LookupOrd(int ord)
        {
            if (!(ord >= 0 && ord < sortedValues.Length))
                Debug.Fail("ord>=0&&ord<sortedValues.length");
            if (!(sortedValues[ord] >= 0 && sortedValues[ord] < sortedValues.Length))
                Debug.Fail("sortedValues[ord]>=0&&sortedValues[ord]<sortedValues.length");
            hash.Get(sortedValues[ord], scratch);
            return scratch;
        }

        public override int GetValueCount()
        {
            return hash.Count();
        }
    }

    internal class SortingSortedDocValues : SortedDocValues
    {
        private readonly SortedDocValues @in;
        private readonly int[] ords;
        private int docID = -1;
        internal SortingSortedDocValues(SortedDocValues @in, int[] ords)
        {
            this.@in = @in;
            this.ords = ords;
            if (!(ords != null))
                Debug.Fail("ords!=null");
        }

        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            while (true)
            {
                docID++;
                if (docID == ords.Length)
                {
                    docID = NO_MORE_DOCS;
                    break;
                }

                if (ords[docID] != -1)
                {
                    break;
                } // skip missing docs
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException("use nextDoc instead");
        }

        public override bool AdvanceExact(int target)
        {
            // needed in IndexSorter#StringSorter
            docID = target;
            return ords[target] != -1;
        }

        public override int OrdValue()
        {
            return ords[docID];
        }

        public override long Cost()
        {
            return @in.Cost();
        }

        public override BytesRef LookupOrd(int ord)
        {
            return @in.LookupOrd(ord);
        }

        public override int GetValueCount()
        {
            return @in.GetValueCount();
        }
    }
}
