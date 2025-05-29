using static Org.Apache.Lucene.Util.RamUsageEstimator;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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
internal abstract class DocValuesUpdate
{
    /* Rough logic: OBJ_HEADER + 3*PTR + INT
     * Term: OBJ_HEADER + 2*PTR
     *   Term.field: 2*OBJ_HEADER + 4*INT + PTR + string.length*CHAR
     *   Term.bytes: 2*OBJ_HEADER + 2*INT + PTR + bytes.length
     * String: 2*OBJ_HEADER + 4*INT + PTR + string.length*CHAR
     * T: OBJ_HEADER
     */
    private static readonly int RAW_SIZE_IN_BYTES = 8 * NUM_BYTES_OBJECT_HEADER + 8 * NUM_BYTES_OBJECT_REF + 8 * sizeof(int);
    internal readonly DocValuesType type;
    internal readonly Term term;
    internal readonly string field;
    // used in BufferedDeletes to apply this update only to a slice of docs. It's initialized to
    // BufferedUpdates.MAX_INT
    // since it's safe and most often used this way we save object creations.
    internal readonly int docIDUpTo;
    internal readonly bool hasValue;
    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name = "term">the {@link Term} which determines the documents that will be updated</param>
    /// <param name = "field">the {@link NumericDocValuesField} to update</param>
    protected DocValuesUpdate(DocValuesType type, Term term, string field, int docIDUpTo, bool hasValue)
    {
        if (!(docIDUpTo >= 0))
            Debug.Fail(docIDUpTo + " must be >= 0");
        this.type = type;
        this.term = term;
        this.field = field;
        this.docIDUpTo = docIDUpTo;
        this.hasValue = hasValue;
    }

    internal abstract long ValueSizeInBytes();
    internal long SizeInBytes()
    {
        long sizeInBytes = RAW_SIZE_IN_BYTES;
        sizeInBytes += term.field.Length() * (long)(sizeof(char));
        sizeInBytes += term.bytes.bytes.Length;
        sizeInBytes += field.Length() * (long)(sizeof(char));
        sizeInBytes += ValueSizeInBytes();
        // hasValue
        sizeInBytes += 1;
        return sizeInBytes;
    }

    protected abstract string ValueToString();
    internal abstract void WriteTo(Org.Apache.Lucene.Store.DataOutput output);
    internal virtual bool HasValue()
    {
        return hasValue;
    }

    public override string ToString()
    {
        return "term=" + term + ",field=" + field + ",value=" + ValueToString() + ",docIDUpTo=" + docIDUpTo;
    }

    /// <summary>
    /// An in-place update to a binary DocValues field
    /// </summary>
    internal sealed class BinaryDocValuesUpdate : DocValuesUpdate
    {
        private readonly BytesRef value;
        /* Size of BytesRef: 2*INT + ARRAY_HEADER + PTR */
        private static readonly long RAW_VALUE_SIZE_IN_BYTES = 2L * sizeof(int) + NUM_BYTES_ARRAY_HEADER + NUM_BYTES_OBJECT_REF;
        internal BinaryDocValuesUpdate(Term term, string field, BytesRef value) : this(term, field, value, BufferedUpdates.MAX_INT)
        {
        }

        private BinaryDocValuesUpdate(Term term, string field, BytesRef value, int docIDUpTo) : base(DocValuesType.BINARY, term, field, docIDUpTo, value != null)
        {
            this.value = value;
        }

        internal Org.Apache.Lucene.Index.DocValuesUpdate.BinaryDocValuesUpdate PrepareForApply(int docIDUpTo)
        {
            if (docIDUpTo == this.docIDUpTo)
            {
                // it's a final value so we can safely reuse this instance
                return this;
            }

            return new Org.Apache.Lucene.Index.DocValuesUpdate.BinaryDocValuesUpdate(term, field, value, docIDUpTo);
        }

        internal override long ValueSizeInBytes()
        {
            return RAW_VALUE_SIZE_IN_BYTES + (value == null ? 0 : value.bytes.Length);
        }

        protected override string ValueToString()
        {
            return value.ToString();
        }

        internal BytesRef GetValue()
        {
            if (!(hasValue))
                Debug.Fail("getValue should only be called if this update has a value");
            return value;
        }

        internal override void WriteTo(Org.Apache.Lucene.Store.DataOutput @out)
        {
            if (!(hasValue))
                Debug.Fail("hasValue");
            @out.WriteVInt(value.length);
            @out.WriteBytes(value.bytes, value.offset, value.length);
        }

        internal static BytesRef ReadFrom(Org.Apache.Lucene.Store.DataInput @in, BytesRef scratch)
        {
            scratch.length = @in.ReadVInt();
            if (scratch.bytes.Length < scratch.length)
            {
                scratch.bytes = ArrayUtil.Grow(scratch.bytes, scratch.length);
            }

            @in.ReadBytes(scratch.bytes, 0, scratch.length);
            return scratch;
        }
    }

    /// <summary>
    /// An in-place update to a numeric DocValues field
    /// </summary>
    internal sealed class NumericDocValuesUpdate : DocValuesUpdate
    {
        private readonly long value;
        internal NumericDocValuesUpdate(Term term, string field, long value) : this(term, field, value, BufferedUpdates.MAX_INT, true)
        {
        }

        internal NumericDocValuesUpdate(Term term, string field, long value) : this(term, field, value != null ? value : -1, BufferedUpdates.MAX_INT, value != null)
        {
        }

        private NumericDocValuesUpdate(Term term, string field, long value, int docIDUpTo, bool hasValue) : base(DocValuesType.NUMERIC, term, field, docIDUpTo, hasValue)
        {
            this.value = value;
        }

        internal Org.Apache.Lucene.Index.DocValuesUpdate.NumericDocValuesUpdate PrepareForApply(int docIDUpTo)
        {
            if (docIDUpTo == this.docIDUpTo)
            {
                return this;
            }

            return new Org.Apache.Lucene.Index.DocValuesUpdate.NumericDocValuesUpdate(term, field, value, docIDUpTo, hasValue);
        }

        internal override long ValueSizeInBytes()
        {
            return sizeof(long) ;
        }

        protected override string ValueToString()
        {
            return hasValue ? Convert.ToString(value) : "null";
        }

        internal override void WriteTo(Org.Apache.Lucene.Store.DataOutput @out)
        {
            if (!(hasValue))
                Debug.Fail("hasValue");
            @out.WriteZLong(value);
        }

        internal static long ReadFrom(Org.Apache.Lucene.Store.DataInput @in)
        {
            return @in.ReadZLong();
        }

        internal long GetValue()
        {
            if (!(hasValue))
                Debug.Fail("getValue should only be called if this update has a value");
            return value;
        }
    }
}