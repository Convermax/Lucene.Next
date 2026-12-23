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
internal sealed class NumericDocValuesFieldUpdates : DocValuesFieldUpdates
{
    // TODO: can't this just be NumericDocValues now?  avoid boxing the long value...
    internal sealed class Iterator : DocValuesFieldUpdates.AbstractIterator
    {
        private readonly AbstractPagedMutable values;
        private readonly long minValue;
        private long value;
        internal Iterator(int size, long minValue, AbstractPagedMutable values, PagedMutable docs, long delGen) : base(size, docs, delGen)
        {
            this.values = values;
            this.minValue = minValue;
        }

        internal override long LongValue()
        {
            return value;
        }

        internal override BytesRef BinaryValue()
        {
            throw new NotSupportedException();
        }

        protected override void Set(long idx)
        {
            value = values[idx] + minValue;
        }
    }

    private AbstractPagedMutable values;
    private readonly long minValue;
    internal NumericDocValuesFieldUpdates(long delGen, string field, int maxDoc) : this(delGen, field, DocValuesType.NUMERIC, maxDoc)
    {
    }

    internal NumericDocValuesFieldUpdates(long delGen, string field, DocValuesType type, int maxDoc) : base(maxDoc, delGen, field, type)
    {
        // we don't know the min/max range so we use the growable writer here to adjust as we go.
        values = new PagedGrowableWriter(1, PAGE_SIZE, 1, PackedInts.DEFAULT);
        minValue = 0;
    }

    internal NumericDocValuesFieldUpdates(long delGen, string field, long minValue, long maxValue, int maxDoc) : this(delGen, field, DocValuesType.NUMERIC, minValue, maxValue, maxDoc)
    {
    }

    internal NumericDocValuesFieldUpdates(long delGen, string field, DocValuesType type, long minValue, long maxValue, int maxDoc) : base(maxDoc, delGen, field, type)
    {
        if (Asserts.Enabled && !(minValue <= maxValue))
            throw new InvalidOperationException("minValue must be <= maxValue [" + minValue + " > " + maxValue + "]");
        int bitsPerValue = PackedInts.UnsignedBitsRequired(maxValue - minValue);
        values = new PagedMutable(1, PAGE_SIZE, bitsPerValue, PackedInts.DEFAULT);
        this.minValue = minValue;
    }

    internal override void Add(int doc, BytesRef value)
    {
        throw new NotSupportedException();
    }

    internal override void Add(int docId, DocValuesFieldUpdates.Iterator iterator)
    {
        Add(docId, iterator.LongValue());
    }

    internal override void Add(int doc, long value)
    {
        lock (this)
        {
            int add = Add(doc);
            values[add] = value - minValue;
        }
    }

    protected override void Swap(int i, int j)
    {
        base.Swap(i, j);
        long tmpVal = values[j];
        values[j] = values[i];
        values[i] = tmpVal;
    }

    protected override void Grow(int size)
    {
        base.Grow(size);
        values = values.Grow(size);
    }

    protected override void Resize(int size)
    {
        base.Resize(size);
        values = values.Resize(size);
    }

    internal override Iterator GetEnumerator()
    {
        EnsureFinished();
        return new Iterator(size, minValue, values, docs, delGen);
    }

    public override long RamBytesUsed()
    {
        return values.RamBytesUsed() + base.RamBytesUsed() + sizeof(long) + RamUsageEstimator.NUM_BYTES_OBJECT_REF;
    }

    internal class SingleValueNumericDocValuesFieldUpdates : DocValuesFieldUpdates
    {
        private readonly long value;
        private readonly Lucene.Util.BitSet bitSet;
        private Lucene.Util.BitSet hasNoValue;
        private bool hasAtLeastOneValue;
        internal SingleValueNumericDocValuesFieldUpdates(long delGen, string field, int maxDoc, long value) : this(delGen, field, DocValuesType.NUMERIC, maxDoc, value)
        {
        }

        internal SingleValueNumericDocValuesFieldUpdates(long delGen, string field, DocValuesType type, int maxDoc, long value) : base(maxDoc, delGen, field, type)
        {
            this.bitSet = new SparseFixedBitSet(maxDoc);
            this.value = value;
        }

        // pkg private for testing
        internal virtual long LongValue()
        {
            return value;
        }

        internal override void Add(int doc, long value)
        {
            if (Asserts.Enabled && !(this.value == value))
                throw new InvalidOperationException("this.value==value");
            bitSet.Set(doc);
            this.hasAtLeastOneValue = true;
            if (hasNoValue != null)
            {
                hasNoValue.Clear(doc);
            }
        }

        internal override void Add(int doc, BytesRef value)
        {
            throw new NotSupportedException();
        }

        internal override void Reset(int doc)
        {
            lock (this)
            {
                anyReset = true;
                bitSet.Set(doc);
                this.hasAtLeastOneValue = true;
                if (hasNoValue == null)
                {
                    hasNoValue = new SparseFixedBitSet(maxDoc);
                }

                hasNoValue.Set(doc);
            }
        }

        internal override void Add(int docId, DocValuesFieldUpdates.Iterator iterator)
        {
            throw new NotSupportedException();
        }

        internal override bool Any()
        {
            lock (this)
            {
                return base.Any() || hasAtLeastOneValue;
            }
        }

        public override long RamBytesUsed()
        {
            return base.RamBytesUsed() + bitSet.RamBytesUsed() + (hasNoValue == null ? 0 : hasNoValue.RamBytesUsed());
        }

        internal override DocValuesFieldUpdates.Iterator GetEnumerator()
        {
            BitSetIterator iterator = new BitSetIterator(bitSet, maxDoc);
            return new AnonymousIEnumerator(this, iterator);
        }

        private sealed class AnonymousIEnumerator : DocValuesFieldUpdates.Iterator
        {
            public override int DocID()
            {
                return iterator.DocID();
            }

            public override int NextDoc()
            {
                return iterator.NextDoc();
            }

            internal override long LongValue()
            {
                return this.pclass.value;
            }

            internal override BytesRef BinaryValue()
            {
                throw new NotSupportedException();
            }

            internal override long DelGen()
            {
                return this.pclass.delGen;
            }

            internal override bool HasValue()
            {
                if (this.pclass.hasNoValue != null)
                {
                    return this.pclass.hasNoValue[DocID()] == false;
                }

                return true;
            }

            private readonly SingleValueNumericDocValuesFieldUpdates pclass;
            private readonly BitSetIterator iterator;
            public AnonymousIEnumerator(SingleValueNumericDocValuesFieldUpdates pclass, BitSetIterator iterator)
            {
                this.pclass = pclass;
                this.iterator = iterator;
            }
        }

    }
}