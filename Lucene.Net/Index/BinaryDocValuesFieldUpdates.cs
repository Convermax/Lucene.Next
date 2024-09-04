using Lucene.Document;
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

        internal override BytesRef BinaryValue()
        {
            value.offset = offset;
            value.length = length;
            return value;
        }

        protected override void Set(long idx)
        {
            offset = (int)(offsets[idx]);
            length = (int)(lengths[idx]);
        }

        internal override long LongValue()
        {
            throw new NotSupportedException();
        }
    }

    private PagedGrowableWriter offsets, lengths;
    private BytesRefBuilder values;
    public BinaryDocValuesFieldUpdates(long delGen, string field, int maxDoc) : base(maxDoc, delGen, field, DocValuesType.BINARY)
    {
        offsets = new PagedGrowableWriter(1, PAGE_SIZE, 1, PackedInts.FAST);
        lengths = new PagedGrowableWriter(1, PAGE_SIZE, 1, PackedInts.FAST);
        values = new BytesRefBuilder();
    }

    internal override void Add(int doc, long value)
    {
        throw new NotSupportedException();
    }

    internal override void Add(int docId, DocValuesFieldUpdates.Iterator iterator)
    {
        Add(docId, iterator.BinaryValue());
    }

    internal override void Add(int doc, BytesRef value)
    {
        lock (this)
        {
            int index = Add(doc);
            offsets[index] = values.Length();
            lengths[index] = value.length;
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

    internal override DocValuesFieldUpdates.Iterator GetEnumerator()
    {
        EnsureFinished();
        return new BinaryDocValuesFieldUpdates.Iterator(size, offsets, lengths, docs, values.Get(), delGen);
    }

    public override long RamBytesUsed()
    {
        return base.RamBytesUsed() + offsets.RamBytesUsed() + lengths.RamBytesUsed() + RamUsageEstimator.NUM_BYTES_OBJECT_HEADER + 2 * sizeof(int) + 3 * (long)(RamUsageEstimator.NUM_BYTES_OBJECT_REF) + values.Bytes().Length;
    }

    public override void Add(int docId, System.Collections.Generic.IEnumerator iterator)
    {
        throw new NotImplementedException();
    }
}