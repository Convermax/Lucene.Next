using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Index;

/// <summary>
/// A <see cref="DocValuesFieldUpdates"/> which holds updates of documents, of a single <see cref="Lucene.Documents.BinaryDocValuesField"/>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
internal sealed class BinaryDocValuesFieldUpdates : DocValuesFieldUpdates
{
    private sealed new class Iterator : DocValuesFieldUpdates.AbstractIterator
    {
        private readonly PagedGrowableWriter offsets;
        private readonly PagedGrowableWriter lengths;
        private readonly BytesRef value;
        private int offset, length;
        internal Iterator(int size, PagedGrowableWriter offsets, PagedGrowableWriter lengths, PagedMutable docs, BytesRef values, long delGen) : base(size, docs, delGen)
        {
            this.offsets = offsets;
            this.lengths = lengths;
            value = values.Clone();
        }

        internal override BytesRef BinaryValue
        {
            get
            {
                value.Offset = offset;
                value.Length = length;
                return value;
            }
        }

        protected override void Set(long idx)
        {
            offset = (int)offsets[idx];
            length = (int)lengths[idx];
        }

        internal override long LongValue
        {
            get
            {
                throw new NotSupportedException();
            }
        }
    }

    private PagedGrowableWriter offsets, lengths;
    private BytesRefBuilder values;
    public BinaryDocValuesFieldUpdates(long delGen, string field, int maxDoc) : base(maxDoc, delGen, field, DocValuesType.Binary)
    {
        offsets = new PagedGrowableWriter(1, PageSize, 1, PackedInts.Fast);
        lengths = new PagedGrowableWriter(1, PageSize, 1, PackedInts.Fast);
        values = new BytesRefBuilder();
    }

    internal override void Add(int doc, long value)
    {
        throw new NotSupportedException();
    }

    internal override void Add(int docId, DocValuesFieldUpdates.Iterator iterator)
    {
        Add(docId, iterator.BinaryValue);
    }

    internal override void Add(int doc, BytesRef value)
    {
        lock (this)
        {
            int index = Add(doc);
            offsets[index] = values.Length;
            lengths[index] = value.Length;
            values.Append(value);
        }
    }

    protected override void Swap(int i, int j)
    {
        base.Swap(i, j);
        long tmpOffset = offsets[j];
        offsets[j] = offsets[i];
        offsets[i] = tmpOffset;
        long tmpLength = lengths[j];
        lengths[j] = lengths[i];
        lengths[i] = tmpLength;
    }

    protected override void Grow(int size)
    {
        base.Grow(size);
        offsets = offsets.Grow(size);
        lengths = lengths.Grow(size);
    }

    protected override void Resize(int size)
    {
        base.Resize(size);
        offsets = offsets.Resize(size);
        lengths = lengths.Resize(size);
    }

    internal override DocValuesFieldUpdates.Iterator GetIterator()
    {
        EnsureFinished();
        return new BinaryDocValuesFieldUpdates.Iterator(size, offsets, lengths, docs, values.Get(), delGen);
    }

    public override long RamBytesUsed => base.RamBytesUsed + offsets.RamBytesUsed + lengths.RamBytesUsed + RamUsageEstimator.NumBytesObjectHeader + 2 * sizeof(int) + 3 * (long)RamUsageEstimator.NumBytesObjectRef + values.Bytes.Length;
}
