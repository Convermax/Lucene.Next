using Lucene.Codecs;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Index;

/// <summary>
/// Buffers up pending byte[] per doc, then flushes when segment flushes.
/// </summary>
internal class BinaryDocValuesWriter : IDocValuesWriter<BinaryDocValues>
{
    /// <summary>
    /// Maximum length for a binary field.
    /// </summary>
    private static readonly int MaxLength = ArrayUtil.MaxArrayLength;
    // 4 kB block sizes for PagedBytes storage:
    private static readonly int BlockBits = 12;
    private readonly PagedBytes bytes;
    private readonly DataOutput bytesOut;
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
        this.bytes = new PagedBytes(BlockBits);
        this.bytesOut = bytes.GetDataOutput();
        this.lengths = PackedLongValues.DeltaPackedBuilder(PackedInts.Compact);
        this.iwBytesUsed = iwBytesUsed;
        this.docsWithField = new DocsWithFieldSet();
        this.bytesUsed = lengths.RamBytesUsed + docsWithField.RamBytesUsed;
        iwBytesUsed.AddAndGet(bytesUsed);
    }

    public virtual void AddValue(int docID, BytesRef value)
    {
        if (docID <= lastDocID)
        {
            throw new ArgumentException("DocValuesField \"" + fieldInfo.Name + "\" appears more than once in this document (only one value is allowed per field)");
        }

        if (value == null)
        {
            throw new ArgumentException("field=\"" + fieldInfo.Name + "\": null value not allowed");
        }

        if (value.Length > MaxLength)
        {
            throw new ArgumentException("DocValuesField \"" + fieldInfo.Name + "\" is too large, must be <= " + MaxLength);
        }

        maxLength = Math.Max(value.Length, maxLength);
        lengths.Add(value.Length);
        try
        {
            bytesOut.WriteBytes(value.Bytes, value.Offset, value.Length);
        }
        catch (IOException ioe)
        {
            // Should never happen!
            throw new Exception(nameof(IOException), ioe);
        }

        docsWithField.Add(docID);
        UpdateBytesUsed();
        lastDocID = docID;
    }

    private void UpdateBytesUsed()
    {
        long newBytesUsed = lengths.RamBytesUsed + bytes.RamBytesUsed + docsWithField.RamBytesUsed;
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

    public BinaryDocValues GetDocValues()
    {
        if (finalLengths == null)
        {
            finalLengths = this.lengths.Build();
        }

        FreezeBytes();
        return new BufferedBinaryDocValues(finalLengths, maxLength, bytes.GetDataInput(), docsWithField.GetIterator());
    }

    public virtual void Flush(SegmentWriteState state, Sorter.DocMap sortMap, DocValuesConsumer dvConsumer)
    {
        FreezeBytes();
        if (finalLengths == null)
        {
            finalLengths = this.lengths.Build();
        }

        BinaryDVs sorted;
        if (sortMap != null)
        {
            sorted = new BinaryDVs(state.SegmentInfo.MaxDoc, sortMap, new BufferedBinaryDocValues(finalLengths, maxLength, bytes.GetDataInput(), docsWithField.GetIterator()));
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
                return new BufferedBinaryDocValues(this.pclass.finalLengths, this.pclass.maxLength, this.pclass.bytes.GetDataInput(), this.pclass.docsWithField.GetIterator());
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
        internal readonly DataInput bytesIterator;
        internal BufferedBinaryDocValues(PackedLongValues lengths, int maxLength, DataInput bytesIterator, DocIdSetIterator docsWithFields)
        {
            this.value = new BytesRefBuilder();
            this.value.Grow(maxLength);
            this.lengthsIterator = lengths.GetIterator();
            this.bytesIterator = bytesIterator;
            this.docsWithField = docsWithFields;
        }

        public override int DocID => docsWithField.DocID;

        public override int NextDoc()
        {
            int docID = docsWithField.NextDoc();
            if (docID != NoMoreDocs)
            {
                int length = checked((int)lengthsIterator.Next());
                value.Length = length;
                bytesIterator.ReadBytes(value.Bytes, 0, length);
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

        public override long Cost => docsWithField.Cost;

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            docsWithField.IntoBitSet(upTo, bitSet, offset);
        }

        public override int DocIDRunEnd => docsWithField.DocIDRunEnd;

        public override BytesRef BinaryValue => value.Get();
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
                    return docID = NoMoreDocs;
                }
            }
            while (dvs.offsets[docID] <= 0);
            return docID;
        }

        public override int DocID => docID;

        public override int Advance(int target)
        {
            throw new NotSupportedException("use nextDoc instead");
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException("use nextDoc instead");
        }

        public override BytesRef BinaryValue
        {
            get
            {
                dvs.values.Get(spare, dvs.offsets[docID] - 1);
                return spare.Get();
            }
        }

        public override long Cost => dvs.values.Count;
    }

    internal sealed class BinaryDVs
    {
        internal readonly int[] offsets;
        internal readonly BytesRefArray values;
        internal BinaryDVs(int maxDoc, Sorter.DocMap sortMap, BinaryDocValues oldValues)
        {
            offsets = new int[maxDoc];
            values = new BytesRefArray(Counter.NewCounter());
            // 0 means no values for this document
            int offset = 1;
            int docID;
            while ((docID = oldValues.NextDoc()) != NoMoreDocs)
            {
                int newDocID = sortMap.OldToNew(docID);
                values.Append(oldValues.BinaryValue);
                offsets[newDocID] = offset++;
            }
        }
    }
}
