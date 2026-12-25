using System.Globalization;
using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// Expert: directly create a field for a document. Most users should use one of the sugar
/// subclasses:
/// </para>
/// <list type="bullet">
/// <item><description><see cref="TextField"/>: <see cref="TextReader"/> or <see cref="string"/> indexed for full-text search</description></item>
/// <item><description><see cref="StringField"/>: <see cref="string"/> indexed verbatim as a single token</description></item>
/// <item><description><see cref="IntField"/>: <c>int</c> indexed for exact/range queries.</description></item>
/// <item><description><see cref="LongField"/>: <c>long</c> indexed for exact/range queries.</description></item>
/// <item><description><see cref="FloatField"/>: <c>float</c> indexed for exact/range queries.</description></item>
/// <item><description><see cref="DoubleField"/>: <c>double</c> indexed for exact/range queries.</description></item>
/// <item><description><see cref="SortedDocValuesField"/>: <c>byte[]</c> indexed column-wise for sorting/faceting</description></item>
/// <item><description><see cref="SortedSetDocValuesField"/>: <c>SortedSet&lt;byte[]&gt;</c> indexed column-wise for
///       sorting/faceting</description></item>
/// <item><description><see cref="NumericDocValuesField"/>: <c>long</c> indexed column-wise for sorting/faceting</description></item>
/// <item><description><see cref="SortedNumericDocValuesField"/>: <c>SortedSet&lt;long&gt;</c> indexed column-wise for
///       sorting/faceting</description></item>
/// <item><description><see cref="StoredField"/>: Stored-only value for retrieving in summary results</description></item>
/// </list>
/// <para>
/// A field is a section of a Document. Each field has three parts: name, type and value. Values
/// may be text (String, Reader or pre-analyzed TokenStream), binary (byte[]), or numeric (a Number).
/// Fields are optionally stored in the index, so that they may be returned with hits on the
/// document.
/// </para>
/// <para>
/// NOTE: the field type is an <see cref="IIndexableFieldType"/>. Making changes to the state of the
/// IndexableFieldType will impact any Field it is used in. It is strongly recommended that no
/// changes be made after Field instantiation.
/// </para>
/// </summary>
public class Field : IIndexableField
{
    /// <summary>
    /// Field's type
    /// </summary>
    protected readonly IIndexableFieldType type;
    /// <summary>
    /// Field's name
    /// </summary>
    protected readonly string name;
    /// <summary>
    /// Field's value
    /// </summary>
    protected object fieldsData;
    /// <summary>
    /// Expert: creates a field with no initial value. This is intended to be used by custom <see cref="Lucene.Documents.Field"/> sub-classes with pre-configured <see cref="IIndexableFieldType"/>s.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="type">field type</param>
    /// <exception cref="ArgumentException">if either the name or type is null.</exception>
    protected Field(string name, IIndexableFieldType type)
    {
        if (name == null)
        {
            throw new ArgumentException("name must not be null");
        }

        this.name = name;
        if (type == null)
        {
            throw new ArgumentException("type must not be null");
        }

        this.type = type;
    }

    /// <summary>
    /// Create field with Reader value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="reader">reader value</param>
    /// <param name="type">field type</param>
    /// <exception cref="ArgumentException">if either the name or type is null, or if the field's type is
    ///     stored(), or if tokenized() is false.</exception>
    /// <exception cref="NullReferenceException">if the reader is null</exception>
    public Field(string name, TextReader reader, IIndexableFieldType type)
    {
        if (name == null)
        {
            throw new ArgumentException("name must not be null");
        }

        if (type == null)
        {
            throw new ArgumentException("type must not be null");
        }

        if (reader == null)
        {
            throw new NullReferenceException("reader must not be null");
        }

        if (type.IsStored)
        {
            throw new ArgumentException("fields with a Reader value cannot be stored");
        }

        if (type.IndexOptions != IndexOptions.None && !type.IsTokenized)
        {
            throw new ArgumentException("non-tokenized fields must use String values");
        }

        this.name = name;
        this.fieldsData = reader;
        this.type = type;
    }

    /// <summary>
    /// Create field with TokenStream value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="tokenStream">TokenStream value</param>
    /// <param name="type">field type</param>
    /// <exception cref="ArgumentException">if either the name or type is null, or if the field's type is
    ///     stored(), or if tokenized() is false, or if indexed() is false.</exception>
    /// <exception cref="NullReferenceException">if the tokenStream is null</exception>
    public Field(string name, TokenStream tokenStream, IIndexableFieldType type)
    {
        if (name == null)
        {
            throw new ArgumentException("name must not be null");
        }

        if (tokenStream == null)
        {
            throw new NullReferenceException("tokenStream must not be null");
        }

        if (type.IndexOptions == IndexOptions.None || !type.IsTokenized)
        {
            throw new ArgumentException("TokenStream fields must be indexed and tokenized");
        }

        if (type.IsStored)
        {
            throw new ArgumentException("TokenStream fields cannot be stored");
        }

        this.name = name;
        this.fieldsData = tokenStream;
        this.type = type;
    }

    /// <summary>
    /// <para>
    /// Create field with binary value.
    /// </para>
    /// <para>
    /// NOTE: the provided byte[] is not copied so be sure not to change it until you're done with
    /// this field.
    /// </para>
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">byte array pointing to binary content (not copied)</param>
    /// <param name="type">field type</param>
    /// <exception cref="ArgumentException">if the field name, value or type is null, or the field's type
    ///     is indexed().</exception>
    public Field(string name, byte[] value, IIndexableFieldType type) : this(name, value, 0, value.Length, type)
    {
    }

    /// <summary>
    /// <para>
    /// Create field with binary value.
    /// </para>
    /// <para>
    /// NOTE: the provided byte[] is not copied so be sure not to change it until you're done with
    /// this field.
    /// </para>
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">byte array pointing to binary content (not copied)</param>
    /// <param name="offset">starting position of the byte array</param>
    /// <param name="length">valid length of the byte array</param>
    /// <param name="type">field type</param>
    /// <exception cref="ArgumentException">if the field name, value or type is null, or the field's type
    ///     is indexed().</exception>
    public Field(string name, byte[] value, int offset, int length, IIndexableFieldType type) : this(name, value != null ? new BytesRef(value, offset, length) : null, type)
    {
    }

    /// <summary>
    /// <para>
    /// Create field with binary value.
    /// </para>
    /// <para>
    /// NOTE: the provided BytesRef is not copied so be sure not to change it until you're done with
    /// this field.
    /// </para>
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="bytes">BytesRef pointing to binary content (not copied)</param>
    /// <param name="type">field type</param>
    /// <exception cref="ArgumentException">if the field name, bytes or type is null, or the field's type
    ///     is indexed().</exception>
    public Field(string name, BytesRef bytes, IIndexableFieldType type)
    {
        if (name == null)
        {
            throw new ArgumentException("name must not be null");
        }

        if (bytes == null)
        {
            throw new ArgumentException("bytes must not be null");
        }

        if (type == null)
        {
            throw new ArgumentException("type must not be null");
        }

        if (type.IndexOptions.Subsumes(IndexOptions.DocsAndFreqsAndPositionsAndOffsets) || type.StoreTermVectorOffsets)
        {
            throw new ArgumentException("It doesn't make sense to index offsets on binary fields");
        }

        if (type.IndexOptions != IndexOptions.None && type.IsTokenized)
        {
            throw new ArgumentException("cannot set a BytesRef value on a tokenized field");
        }

        if (type.IndexOptions == IndexOptions.None && type.PointDimensionCount == 0 && type.DocValuesType == DocValuesType.None && type.IsStored == false)
        {
            throw new ArgumentException("it doesn't make sense to have a field that is neither indexed, nor doc-valued, nor stored");
        }

        this.name = name;
        this.fieldsData = bytes;
        this.type = type;
    }

    // TODO: allow direct construction of int, long, float, double value too..?
    /// <summary>
    /// Create field with String value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">string value</param>
    /// <param name="type">field type</param>
    /// <exception cref="ArgumentException">if either the name, value or type is null, or if the field's
    ///     type is neither indexed() nor stored(), or if indexed() is false but storeTermVectors() is
    ///     true.</exception>
    public Field(string name, ICharSequence value, IIndexableFieldType type)
    {
        if (name == null)
        {
            throw new ArgumentException("name must not be null");
        }

        if (value == null)
        {
            throw new ArgumentException("value must not be null");
        }

        if (type == null)
        {
            throw new ArgumentException("type must not be null");
        }

        if (type.IsStored == false && type.IndexOptions == IndexOptions.None)
        {
            throw new ArgumentException("it doesn't make sense to have a field that is neither indexed nor stored");
        }

        this.name = name;
        this.fieldsData = value;
        this.type = type;
    }

    /// <summary>
    /// Create field with String value.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="value">string value</param>
    /// <param name="type">field type</param>
    /// <exception cref="ArgumentException">if either the name, value or type is null, or if the field's
    ///     type is neither indexed() nor stored(), or if indexed() is false but storeTermVectors() is
    ///     true.</exception>
    public Field(string name, string value, IIndexableFieldType type)
    {
        if (name == null)
        {
            throw new ArgumentException("name must not be null");
        }

        if (value == null)
        {
            throw new ArgumentException("value must not be null");
        }

        if (type == null)
        {
            throw new ArgumentException("type must not be null");
        }

        if (type.IsStored == false && type.IndexOptions == IndexOptions.None)
        {
            throw new ArgumentException("it doesn't make sense to have a field that is neither indexed nor stored");
        }

        this.name = name;
        this.fieldsData = value;
        this.type = type;
    }

    /// <summary>
    /// The value of the field as a String, or null. If null, the Reader value or binary value is used.
    /// Exactly one of StringValue, ReaderValue, and BinaryValue must be set.
    /// </summary>
    public virtual string StringValue
    {
        get
        {
            if (fieldsData is string sfd)
            {
                return sfd;
            }
            else if (fieldsData is ICharSequence || fieldsData is Number)
            {
                return fieldsData.ToString();
            }
            else if (fieldsData is long l)
            {
                return l.ToString(CultureInfo.InvariantCulture);
            }
            else if (fieldsData is int i)
            {
                return i.ToString(CultureInfo.InvariantCulture);
            }
            else if (fieldsData is float f)
            {
                return JavaText.Format(f);
            }
            else if (fieldsData is double d)
            {
                return JavaText.Format(d);
            }
            else
            {
                return null;
            }
        }
    }

    public virtual ICharSequence CharSequenceValue => fieldsData is ICharSequence ? (ICharSequence)fieldsData : CharBuffer.Wrap(StringValue);

    /// <summary>
    /// The value of the field as a Reader, or null. If null, the String value or binary value is used.
    /// Exactly one of StringValue, ReaderValue, and BinaryValue must be set.
    /// </summary>
    public virtual TextReader ReaderValue => fieldsData is TextReader ? (TextReader)fieldsData : null;

    /// <summary>
    /// The TokenStream for this field to be used when indexing, or null. If null, the Reader value or
    /// String value is analyzed to produce the indexed tokens.
    /// </summary>
    public virtual TokenStream TokenStreamValue => fieldsData is TokenStream ? (TokenStream)fieldsData : null;

    /// <summary>
    /// <para>
    /// Expert: change the value of this field. This can be used during indexing to re-use a single
    /// Field instance to improve indexing speed by avoiding GC cost of new'ing and reclaiming Field
    /// instances. Typically a single <see cref="Document"/> instance is re-used as well. This helps most on
    /// small documents.
    /// </para>
    /// <para>
    /// Each Field instance should only be used once within a single <see cref="Document"/> instance. See
    /// <see href="http://wiki.apache.org/lucene-java/ImproveIndexingSpeed">ImproveIndexingSpeed</see> for
    /// details.
    /// </para>
    /// </summary>
    public virtual void SetStringValue(string value)
    {
        if (!(fieldsData is string))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to String");
        }

        if (value == null)
        {
            throw new ArgumentException("value must not be null");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Expert: change the value of this field. See <see cref="SetStringValue(string)"/>.
    /// </summary>
    public virtual void SetReaderValue(TextReader value)
    {
        if (!(fieldsData is TextReader))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to Reader");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Expert: change the value of this field. See <see cref="SetStringValue(string)"/>.
    /// </summary>
    public virtual void SetBytesValue(byte[] value)
    {
        SetBytesValue(new BytesRef(value));
    }

    /// <summary>
    /// <para>
    /// Expert: change the value of this field. See <see cref="SetStringValue(string)"/>.
    /// </para>
    /// <para>
    /// NOTE: the provided BytesRef is not copied so be sure not to change it until you're done with
    /// this field.
    /// </para>
    /// </summary>
    public virtual void SetBytesValue(BytesRef value)
    {
        if (!(fieldsData is BytesRef))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to BytesRef");
        }

        if (value == null)
        {
            throw new ArgumentException("value must not be null");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Expert: change the value of this field. See <see cref="SetStringValue(string)"/>.
    /// </summary>
    public virtual void SetByteValue(byte value)
    {
        if (!(fieldsData is byte))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to Byte");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Expert: change the value of this field. See <see cref="SetStringValue(string)"/>.
    /// </summary>
    public virtual void SetShortValue(short value)
    {
        if (!(fieldsData is short))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to Short");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Expert: change the value of this field. See <see cref="SetStringValue(string)"/>.
    /// </summary>
    public virtual void SetIntValue(int value)
    {
        if (!(fieldsData is int))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to Integer");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Expert: change the value of this field. See <see cref="SetStringValue(string)"/>.
    /// </summary>
    public virtual void SetLongValue(long value)
    {
        if (!(fieldsData is long))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to Long");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Expert: change the value of this field. See <see cref="SetStringValue(string)"/>.
    /// </summary>
    public virtual void SetFloatValue(float value)
    {
        if (!(fieldsData is float))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to Float");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Expert: change the value of this field. See <see cref="SetStringValue(string)"/>.
    /// </summary>
    public virtual void SetDoubleValue(double value)
    {
        if (!(fieldsData is double))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to Double");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Expert: sets the token stream to be used for indexing.
    /// </summary>
    public virtual void SetTokenStream(TokenStream tokenStream)
    {
        if (!(fieldsData is TokenStream))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to TokenStream");
        }

        this.fieldsData = tokenStream;
    }

    public virtual string Name => name;

    public virtual Number NumericValue
    {
        get
        {
            if (fieldsData is Number n)
            {
                return n;
            }
            else if (fieldsData is long l)
            {
                return (Number)l;
            }
            else if (fieldsData is int i)
            {
                return (Number)i;
            }
            else if (fieldsData is float f)
            {
                return (Number)f;
            }
            else if (fieldsData is double d)
            {
                return (Number)d;
            }
            else
            {
                return null;
            }
        }
    }

    public virtual BytesRef BinaryValue
    {
        get
        {
            if (fieldsData is BytesRef br)
            {
                return br;
            }
            else
            {
                return null;
            }
        }
    }

    /// <summary>
    /// Prints a Field for human consumption.
    /// </summary>
    public override string ToString()
    {
        StringBuilder result = new StringBuilder();
        result.Append(type.ToString());
        result.Append('<');
        result.Append(name);
        result.Append(':');
        if (fieldsData != null)
        {
            result.Append(fieldsData);
        }

        result.Append('>');
        return result.ToString();
    }

    /// <summary>
    /// Returns the <see cref="Lucene.Documents.FieldType"/> for this field.
    /// </summary>
    public virtual IIndexableFieldType FieldType => type;

    public virtual InvertableType? InvertableType => Lucene.Documents.InvertableType.TokenStream;

    public virtual TokenStream GetTokenStream(Analyzer analyzer, TokenStream reuse)
    {
        if (FieldType.IndexOptions == IndexOptions.None)
        {
            // Not indexed
            return null;
        }

        if (!FieldType.IsTokenized)
        {
            if (StringValue != null)
            {
                if (!(reuse is StringTokenStream))
                {
                    // lazy init the TokenStream as it is heavy to instantiate
                    // (attributes,...) if not needed
                    reuse = new StringTokenStream();
                }

                ((StringTokenStream)reuse).SetValue(StringValue);
                return reuse;
            }
            else if (BinaryValue != null)
            {
                if (!(reuse is BinaryTokenStream))
                {
                    // lazy init the TokenStream as it is heavy to instantiate
                    // (attributes,...) if not needed
                    reuse = new BinaryTokenStream();
                }

                ((BinaryTokenStream)reuse).SetValue(BinaryValue);
                return reuse;
            }
            else
            {
                throw new ArgumentException("Non-Tokenized Fields must have a String value");
            }
        }

        if (TokenStreamValue != null)
        {
            return TokenStreamValue;
        }
        else if (ReaderValue != null)
        {
            return analyzer.GetTokenStream(Name, ReaderValue);
        }
        else if (StringValue != null)
        {
            return analyzer.GetTokenStream(Name, StringValue);
        }

        throw new ArgumentException("Field must have either TokenStream, String, Reader or Number value; got " + this);
    }

    private sealed class BinaryTokenStream : TokenStream
    {
        private readonly IBytesTermAttribute bytesAtt;
        private bool used = true;
        private BytesRef value;
        /// <summary>
        /// <para>
        /// Creates a new TokenStream that returns a BytesRef as single token.
        /// </para>
        /// <para>
        /// Warning: Does not initialize the value, you must call <see cref="SetValue(BytesRef)"/>
        /// afterwards!
        /// </para>
        /// </summary>
        internal BinaryTokenStream()
        {
            bytesAtt = AddAttribute<IBytesTermAttribute>(typeof(IBytesTermAttribute));
        }

        public void SetValue(BytesRef value)
        {
            this.value = value;
        }

        public override bool IncrementToken()
        {
            if (used)
            {
                return false;
            }

            ClearAttributes();
            bytesAtt.SetBytesRef(value);
            used = true;
            return true;
        }

        public override void Reset()
        {
            used = false;
        }

        public override void Dispose()
        {
            value = null;
        }
    }

    private sealed class StringTokenStream : TokenStream
    {
        private readonly ICharTermAttribute termAttribute;
        private readonly IOffsetAttribute offsetAttribute;
        private bool used = true;
        private string value = null;
        /// <summary>
        /// <para>
        /// Creates a new TokenStream that returns a String as single token.
        /// </para>
        /// <para>
        /// Warning: Does not initialize the value, you must call <see cref="SetValue(string)"/>
        /// afterwards!
        /// </para>
        /// </summary>
        internal StringTokenStream()
        {
            termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            offsetAttribute = AddAttribute<IOffsetAttribute>(typeof(IOffsetAttribute));
        }

        /// <summary>
        /// Sets the string value.
        /// </summary>
        internal void SetValue(string value)
        {
            this.value = value;
        }

        public override bool IncrementToken()
        {
            if (used)
            {
                return false;
            }

            ClearAttributes();
            termAttribute.Append(value);
            offsetAttribute.SetOffset(0, value.Length);
            used = true;
            return true;
        }

        public override void End()
        {
            base.End();
            int finalOffset = value.Length;
            offsetAttribute.SetOffset(finalOffset, finalOffset);
        }

        public override void Reset()
        {
            used = false;
        }

        public override void Dispose()
        {
            value = null;
        }
    }

    /// <summary>
    /// Specifies whether and how a field should be stored.
    /// </summary>
    public enum Store
    {
        /// <summary>
        /// Store the original field value in the index. This is useful for short texts like a document's
        /// title which should be displayed with the results. The value is stored in its original form,
        /// i.e. no analyzer is used before it is stored.
        /// </summary>
        Yes,
        /// <summary>
        /// Do not store the field value in the index.
        /// </summary>
        No
    }

    public virtual StoredValue StoredValue
    {
        get
        {
            if (FieldType.IsStored == false)
            {
                return null;
            }

            return fieldsData switch
            {
                null => throw new ArgumentException("fieldsData is unset"),
                int i => new StoredValue(i),
                long l => new StoredValue(l),
                float f => new StoredValue(f),
                double d => new StoredValue(d),
                BytesRef br => new StoredValue(br),
                StoredFieldDataInput sfdi => new StoredValue(sfdi),
                string s => new StoredValue(s),
                _ => throw new InvalidOperationException("Cannot store value of type " + fieldsData.GetType())
            };
        }
    }
}
