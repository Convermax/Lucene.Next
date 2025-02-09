using static Lucene.Search.DocIdSetIterator;
using Lucene.Codecs;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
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

namespace Lucene.Index;
internal class BinaryDocValuesWriter : DocValuesWriter<BinaryDocValues>
{
    /// <summary>
    /// Maximum length for a binary field.
    /// </summary>
    private static readonly int MAX_LENGTH = ArrayUtil.MAX_ARRAY_LENGTH;
    // 4 kB block sizes for PagedBytes storage:
    private static readonly int BLOCK_BITS = 12;
    private readonly PagedBytes bytes;
    private readonly Lucene.Store.DataOutput bytesOut;
    private readonly Counter iwBytesUsed;
    private readonly PackedLongValues.Builder lengths;
    private DocsWithFieldSet docsWithField;
    private readonly FieldInfo fieldInfo;
    private long bytesUsed;
    private int lastDocID = -1;
    private int maxLength = 0;
    private bool frozen;
    private PackedLongValues finalLengths;
    internal BinaryDocValuesWriter(FieldInfo fieldInfo, Counter iwBytesUsed)
    {
        this.fieldInfo = fieldInfo;
        this.bytes = new PagedBytes(BLOCK_BITS);
        this.bytesOut = bytes.GetDataOutput();
        this.lengths = PackedLongValues.DeltaPackedBuilder(PackedInts.COMPACT);
        this.iwBytesUsed = iwBytesUsed;
        this.docsWithField = new DocsWithFieldSet();
        this.bytesUsed = lengths.RamBytesUsed() + docsWithField.RamBytesUsed();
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
            throw new ArgumentException("field=\"" + fieldInfo.name + "\": null value not allowed");
        }

        if (value.length > MAX_LENGTH)
        {
            throw new ArgumentException("DocValuesField \"" + fieldInfo.name + "\" is too large, must be <= " + MAX_LENGTH);
        }

        maxLength = Math.Max(value.length, maxLength);
        lengths.Add(value.length);
        try
        {
            bytesOut.WriteBytes(value.bytes, value.offset, value.length);
        }
        catch (System.IO.IOException ioe)
        {
            // Should never happen!
            throw new Exception(nameof(IOException),ioe);
        }

        docsWithField.Add(docID);
        UpdateBytesUsed();
        lastDocID = docID;
    }

    private void UpdateBytesUsed()
    {
        long newBytesUsed = lengths.RamBytesUsed() + bytes.RamBytesUsed() + docsWithField.RamBytesUsed();
        iwBytesUsed.AddAndGet(newBytesUsed - bytesUsed);
        bytesUsed = newBytesUsed;
    }

    // Freezes the PagedBytes exactly once. getDocValues() may be called before flush() (e.g. when
    // index sorting on this field reads the in-RAM values), so we cannot rely on flush() being the
    // first to freeze.
    private void FreezeBytes()
    {
        if (frozen == false)
        {
            bytes.Freeze(false);
            frozen = true;
        }
    }

    internal override BinaryDocValues GetDocValues()
    {
        if (finalLengths == null)
        {
            finalLengths = this.lengths.Build();
        }

        FreezeBytes();
        return new BufferedBinaryDocValues(finalLengths, maxLength, bytes.GetDataInput(), docsWithField.GetEnumerator());
    }

    public virtual void Flush(SegmentWriteState state, Lucene.Index.Sorter.DocMap sortMap, DocValuesConsumer dvConsumer)
    {
        FreezeBytes();
        if (finalLengths == null)
        {
            finalLengths = this.lengths.Build();
        }

        BinaryDVs sorted;
        if (sortMap != null)
        {
            sorted = new BinaryDVs(state.segmentInfo.MaxDoc(), sortMap, new BufferedBinaryDocValues(finalLengths, maxLength, bytes.GetDataInput(), docsWithField.GetEnumerator()));
        }
        else
        {
            sorted = null;
        }

        dvConsumer.AddBinaryField(fieldInfo, new AnonymousEmptyDocValuesProducer(sorted, this));
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        public override BinaryDocValues GetBinary(FieldInfo fieldInfoIn)
        {
            if (fieldInfoIn != this.pclass.fieldInfo)
            {
                throw new ArgumentException("wrong fieldInfo");
            }

            if (sorted == null)
            {
                return new BufferedBinaryDocValues(this.pclass.finalLengths, this.pclass.maxLength, this.pclass.bytes.GetDataInput(), this.pclass.docsWithField.GetEnumerator());
            }
            else
            {
                return new SortingBinaryDocValues(sorted);
            }
        }

        private BinaryDocValuesWriter pclass;
        private BinaryDVs? sorted;

        public AnonymousEmptyDocValuesProducer(BinaryDVs? sorted, BinaryDocValuesWriter pclass)
        {
            this.pclass = pclass;
            this.sorted = sorted;
        }
    }

    // iterates over the values we have in ram
    private class BufferedBinaryDocValues : BinaryDocValues
    {
        internal readonly BytesRefBuilder value;
        internal readonly PackedLongValues.Iterator lengthsIterator;
        internal readonly DocIdSetIterator docsWithField;
        internal readonly Lucene.Store.DataInput bytesIterator;
        internal BufferedBinaryDocValues(PackedLongValues lengths, int maxLength, Lucene.Store.DataInput bytesIterator, DocIdSetIterator docsWithFields)
        {
            this.value = new BytesRefBuilder();
            this.value.Grow(maxLength);
            this.lengthsIterator = lengths.GetEnumerator();
            this.bytesIterator = bytesIterator;
            this.docsWithField = docsWithFields;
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
                int length = checked((int)lengthsIterator.Next());
                value.SetLength(length);
                bytesIterator.ReadBytes(value.Bytes(), 0, length);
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

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            docsWithField.IntoBitSet(upTo, bitSet, offset);
        }

        public override int DocIDRunEnd()
        {
            return docsWithField.DocIDRunEnd();
        }

        public override BytesRef BinaryValue()
        {
            return value.Get();
        }
    }

    internal class SortingBinaryDocValues : BinaryDocValues
    {
        private readonly BinaryDVs dvs;
        private readonly BytesRefBuilder spare = new BytesRefBuilder();
        private int docID = -1;
        internal SortingBinaryDocValues(BinaryDVs dvs)
        {
            this.dvs = dvs;
        }

        public override int NextDoc()
        {
            do
            {
                docID++;
                if (docID == dvs.offsets.Length)
                {
                    return docID = NO_MORE_DOCS;
                }
            }
            while (dvs.offsets[docID] <= 0);
            return docID;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException("use nextDoc instead");
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException("use nextDoc instead");
        }

        public override BytesRef BinaryValue()
        {
            dvs.values.Get(spare, dvs.offsets[docID] - 1);
            return spare.Get();
        }

        public override long Cost()
        {
            return dvs.values.Size();
        }
    }

    internal sealed class BinaryDVs
    {
        internal readonly int[] offsets;
        internal readonly BytesRefArray values;
        internal BinaryDVs(int maxDoc, Lucene.Index.Sorter.DocMap sortMap, BinaryDocValues oldValues)
        {
            offsets = new int[maxDoc];
            values = new BytesRefArray(Counter.NewCounter());
            // 0 means no values for this document
            int offset = 1;
            int docID;
            while ((docID = oldValues.NextDoc()) != NO_MORE_DOCS)
            {
                int newDocID = sortMap.OldToNew(docID);
                values.Append(oldValues.BinaryValue());
                offsets[newDocID] = offset++;
            }
        }
    }
}
