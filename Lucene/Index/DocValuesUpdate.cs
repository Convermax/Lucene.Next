using System.Globalization;
using Lucene.Store;
using Lucene.Util;
using static Lucene.Util.RamUsageEstimator;

namespace Lucene.Index;

/// <summary>
/// An in-place update to a DocValues field.
/// </summary>
internal abstract class DocValuesUpdate
{
    /* Rough logic: OBJ_HEADER + 3*PTR + INT
     * Term: OBJ_HEADER + 2*PTR
     *   Term.field: 2*OBJ_HEADER + 4*INT + PTR + string.length*CHAR
     *   Term.bytes: 2*OBJ_HEADER + 2*INT + PTR + bytes.length
     * String: 2*OBJ_HEADER + 4*INT + PTR + string.length*CHAR
     * T: OBJ_HEADER
     */
    private static readonly int RawSizeInBytes = 8 * NumBytesObjectHeader + 8 * NumBytesObjectRef + 8 * sizeof(int);
    internal readonly DocValuesType type;
    internal readonly Term term;
    internal readonly string field;
    // used in BufferedDeletes to apply this update only to a slice of docs. It's initialized to
    // BufferedUpdates.MaxInt
    // since it's safe and most often used this way we save object creations.
    internal readonly int docIDUpTo;
    internal readonly bool hasValue;
    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="term">the <see cref="Term"/> which determines the documents that will be updated</param>
    /// <param name="field">the <see cref="Lucene.Documents.NumericDocValuesField"/> to update</param>
    protected DocValuesUpdate(DocValuesType type, Term term, string field, int docIDUpTo, bool hasValue)
    {
        if (Asserts.Enabled && !(docIDUpTo >= 0))
            throw new InvalidOperationException(docIDUpTo + " must be >= 0");
        this.type = type;
        this.term = term;
        this.field = field;
        this.docIDUpTo = docIDUpTo;
        this.hasValue = hasValue;
    }

    internal abstract long ValueSizeInBytes();
    internal long SizeInBytes
    {
        get
        {
            long sizeInBytes = RawSizeInBytes;
            sizeInBytes += term.field.Length * (long)sizeof(char);
            sizeInBytes += term.bytes.Bytes.Length;
            sizeInBytes += this.field.Length * (long)sizeof(char);
            sizeInBytes += ValueSizeInBytes();
            // hasValue
            sizeInBytes += 1;
            return sizeInBytes;
        }
    }

    internal abstract string ValueToString();
    internal abstract void WriteTo(DataOutput output);
    internal virtual bool HasValue => hasValue;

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
        private static readonly long RawValueSizeInBytes = 2L * sizeof(int) + NumBytesArrayHeader + NumBytesObjectRef;
        internal BinaryDocValuesUpdate(Term term, string field, BytesRef value) : this(term, field, value, BufferedUpdates.MaxInt)
        {
        }

        private BinaryDocValuesUpdate(Term term, string field, BytesRef value, int docIDUpTo) : base(DocValuesType.Binary, term, field, docIDUpTo, value != null)
        {
            this.value = value;
        }

        internal DocValuesUpdate.BinaryDocValuesUpdate PrepareForApply(int docIDUpTo)
        {
            if (docIDUpTo == this.docIDUpTo)
            {
                // it's a final value so we can safely reuse this instance
                return this;
            }

            return new DocValuesUpdate.BinaryDocValuesUpdate(term, field, value, docIDUpTo);
        }

        internal override long ValueSizeInBytes()
        {
            return RawValueSizeInBytes + (value == null ? 0 : value.Bytes.Length);
        }

        internal override string ValueToString()
        {
            return value.ToString();
        }

        internal BytesRef Value
        {
            get
            {
                if (Asserts.Enabled && !hasValue)
                    throw new InvalidOperationException("getValue should only be called if this update has a value");
                return value;
            }
        }

        internal override void WriteTo(DataOutput @out)
        {
            if (Asserts.Enabled && !hasValue)
                throw new InvalidOperationException("hasValue");
            @out.WriteVInt(value.Length);
            @out.WriteBytes(value.Bytes, value.Offset, value.Length);
        }

        internal static BytesRef ReadFrom(DataInput @in, BytesRef scratch)
        {
            scratch.Length = @in.ReadVInt();
            if (scratch.Bytes.Length < scratch.Length)
            {
                scratch.Bytes = ArrayUtil.Grow(scratch.Bytes, scratch.Length);
            }

            @in.ReadBytes(scratch.Bytes, 0, scratch.Length);
            return scratch;
        }
    }

    /// <summary>
    /// <para>
    /// An in-place update to a numeric DocValues field.
    /// </para>
    /// <para>
    /// Also used for <c>Lucene.Documents.SortedNumericDocValuesField</c> updates (<c>type == SortedNumeric</c>): such an update sets a single value per matched document, so its
    /// payload is identical to a numeric update — only the doc-values type differs, which drives the
    /// singleton wrapping at write/read time. The updated field may itself be single- or multi-valued:
    /// a single-valued column is physically stored as a <see cref="NumericDocValues"/> column (the codec
    /// only writes an addresses table when a document has more than one value) and reuses the numeric
    /// write path, while a multi-valued column is merged per-doc.
    /// </para>
    /// </summary>
    internal sealed class NumericDocValuesUpdate : DocValuesUpdate
    {
        private readonly long value;
        internal NumericDocValuesUpdate(Term term, string field, long value) : this(DocValuesType.Numeric, term, field, value, BufferedUpdates.MaxInt, true)
        {
        }

        internal NumericDocValuesUpdate(Term term, string field, long? value) : this(DocValuesType.Numeric, term, field, value)
        {
        }

        /// <summary>
        /// Creates a numeric or sorted-numeric update, depending on <c>type</c>.
        /// </summary>
        internal NumericDocValuesUpdate(DocValuesType type, Term term, string field, long? value) : this(type, term, field, value != null ? value.Value : -1, BufferedUpdates.MaxInt, value != null)
        {
        }

        private NumericDocValuesUpdate(DocValuesType type, Term term, string field, long value, int docIDUpTo, bool hasValue) : base(type, term, field, docIDUpTo, hasValue)
        {
            if (Asserts.Enabled && !(type == DocValuesType.Numeric || type == DocValuesType.SortedNumeric))
                throw new InvalidOperationException("unexpected type: " + type.Name());
            this.value = value;
        }

        internal DocValuesUpdate.NumericDocValuesUpdate PrepareForApply(int docIDUpTo)
        {
            if (docIDUpTo == this.docIDUpTo)
            {
                return this;
            }

            return new DocValuesUpdate.NumericDocValuesUpdate(type, term, field, value, docIDUpTo, hasValue);
        }

        internal override long ValueSizeInBytes()
        {
            return sizeof(long);
        }

        internal override string ValueToString()
        {
            return hasValue ? Convert.ToString(value, CultureInfo.InvariantCulture) : "null";
        }

        internal override void WriteTo(DataOutput @out)
        {
            if (Asserts.Enabled && !hasValue)
                throw new InvalidOperationException("hasValue");
            @out.WriteZLong(value);
        }

        internal static long ReadFrom(DataInput @in)
        {
            return @in.ReadZLong();
        }

        internal long Value
        {
            get
            {
                if (Asserts.Enabled && !hasValue)
                    throw new InvalidOperationException("getValue should only be called if this update has a value");
                return value;
            }
        }
    }
}
