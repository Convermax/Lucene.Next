using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Index;
using Lucene.Util;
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
using Number = System.DummyNumber;
using System.Globalization;

namespace Lucene.Document;
public class Field : IndexableField
{
    /// <summary>
    /// Field's type
    /// </summary>
    protected readonly IndexableFieldType type;
    /// <summary>
    /// Field's name
    /// </summary>
    protected readonly string name;
    /// <summary>
    /// Field's value
    /// </summary>
    protected object fieldsData;
    /// <summary>
    /// Expert: creates a field with no initial value. This is intended to be used by custom {@link
    /// Field} sub-classes with pre-configured {@link IndexableFieldType}s.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "type">field type</param>
    /// <exception cref = "IllegalArgumentException">if either the name or type is null.</exception>
    protected Field(string name, IndexableFieldType type)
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
    /// <param name = "name">field name</param>
    /// <param name = "reader">reader value</param>
    /// <param name = "type">field type</param>
    /// <exception cref = "IllegalArgumentException">if either the name or type is null, or if the field's type is
    ///     stored(), or if tokenized() is false.</exception>
    /// <exception cref = "NullPointerException">if the reader is null</exception>
    public Field(string name, System.IO.TextReader reader, IndexableFieldType type)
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

        if (type.IndexOptions != IndexOptions.NONE && !type.IsTokenized)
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
    /// <param name = "name">field name</param>
    /// <param name = "tokenStream">TokenStream value</param>
    /// <param name = "type">field type</param>
    /// <exception cref = "IllegalArgumentException">if either the name or type is null, or if the field's type is
    ///     stored(), or if tokenized() is false, or if indexed() is false.</exception>
    /// <exception cref = "NullPointerException">if the tokenStream is null</exception>
    public Field(string name, TokenStream tokenStream, IndexableFieldType type)
    {
        if (name == null)
        {
            throw new ArgumentException("name must not be null");
        }

        if (tokenStream == null)
        {
            throw new NullReferenceException("tokenStream must not be null");
        }

        if (type.IndexOptions == IndexOptions.NONE || !type.IsTokenized)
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
    /// Create field with binary value.
    /// 
    /// <p>NOTE: the provided byte[] is not copied so be sure not to change it until you're done with
    /// this field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">byte array pointing to binary content (not copied)</param>
    /// <param name = "type">field type</param>
    /// <exception cref = "IllegalArgumentException">if the field name, value or type is null, or the field's type
    ///     is indexed().</exception>
    public Field(string name, byte[] value, IndexableFieldType type) : this(name, value, 0, value.Length, type)
    {
    }

    /// <summary>
    /// Create field with binary value.
    /// 
    /// <p>NOTE: the provided byte[] is not copied so be sure not to change it until you're done with
    /// this field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">byte array pointing to binary content (not copied)</param>
    /// <param name = "offset">starting position of the byte array</param>
    /// <param name = "length">valid length of the byte array</param>
    /// <param name = "type">field type</param>
    /// <exception cref = "IllegalArgumentException">if the field name, value or type is null, or the field's type
    ///     is indexed().</exception>
    public Field(string name, byte[] value, int offset, int length, IndexableFieldType type) : this(name, value != null ? new BytesRef(value, offset, length) : null, type)
    {
    }

    /// <summary>
    /// Create field with binary value.
    /// 
    /// <p>NOTE: the provided BytesRef is not copied so be sure not to change it until you're done with
    /// this field.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "bytes">BytesRef pointing to binary content (not copied)</param>
    /// <param name = "type">field type</param>
    /// <exception cref = "IllegalArgumentException">if the field name, bytes or type is null, or the field's type
    ///     is indexed().</exception>
    public Field(string name, BytesRef bytes, IndexableFieldType type)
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

        if (type.IndexOptions.Subsumes(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS) || type.StoreTermVectorOffsets())
        {
            throw new ArgumentException("It doesn't make sense to index offsets on binary fields");
        }

        if (type.IndexOptions != IndexOptions.NONE && type.IsTokenized)
        {
            throw new ArgumentException("cannot set a BytesRef value on a tokenized field");
        }

        if (type.IndexOptions == IndexOptions.NONE && type.PointDimensionCount() == 0 && type.DocValuesType() == DocValuesType.NONE && type.IsStored == false)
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
    /// <param name = "name">field name</param>
    /// <param name = "value">string value</param>
    /// <param name = "type">field type</param>
    /// <exception cref = "IllegalArgumentException">if either the name, value or type is null, or if the field's
    ///     type is neither indexed() nor stored(), or if indexed() is false but storeTermVectors() is
    ///     true.</exception>
    public Field(string name, ICharSequence value, IndexableFieldType type)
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

        if (type.IsStored == false && type.IndexOptions == IndexOptions.NONE)
        {
            throw new ArgumentException("it doesn't make sense to have a field that is neither indexed nor stored");
        }

        this.name = name;
        this.fieldsData = value;
        this.type = type;
    }
    public Field(string name, string value, IndexableFieldType type)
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

        if (type.IsStored == false && type.IndexOptions == IndexOptions.NONE)
        {
            throw new ArgumentException("it doesn't make sense to have a field that is neither indexed nor stored");
        }

        this.name = name;
        this.fieldsData = value;
        this.type = type;
    }

    /// <summary>
    /// The value of the field as a String, or null. If null, the Reader value or binary value is used.
    /// Exactly one of stringValue(), readerValue(), and binaryValue() must be set.
    /// </summary>
    public virtual string StringValue()
    {
        if(fieldsData is string sfd)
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
            return f.ToString(CultureInfo.InvariantCulture);
        }
        else if (fieldsData is double d)
        {
            return d.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            return null;
        }
    }

    public virtual ICharSequence GetCharSequenceValue()
    {
        return fieldsData is ICharSequence ? (ICharSequence)(fieldsData) : CharBuffer.Wrap(StringValue());
    }

    /// <summary>
    /// The value of the field as a Reader, or null. If null, the String value or binary value is used.
    /// Exactly one of stringValue(), readerValue(), and binaryValue() must be set.
    /// </summary>
    public virtual System.IO.TextReader ReaderValue()
    {
        return fieldsData is System.IO.TextReader ? (System.IO.TextReader)(fieldsData) : null;
    }

    /// <summary>
    /// The TokenStream for this field to be used when indexing, or null. If null, the Reader value or
    /// String value is analyzed to produce the indexed tokens.
    /// </summary>
    public virtual TokenStream TokenStreamValue()
    {
        return fieldsData is TokenStream ? (TokenStream)(fieldsData) : null;
    }

    /// <summary>
    /// Expert: change the value of this field. This can be used during indexing to re-use a single
    /// Field instance to improve indexing speed by avoiding GC cost of new'ing and reclaiming Field
    /// instances. Typically a single {@link Document} instance is re-used as well. This helps most on
    /// small documents.
    /// 
    /// <p>Each Field instance should only be used once within a single {@link Document} instance. See
    /// <a href="http://wiki.apache.org/lucene-java/ImproveIndexingSpeed">ImproveIndexingSpeed</a> for
    /// details.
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
    /// Expert: change the value of this field. See {@link #setStringValue(String)}.
    /// </summary>
    public virtual void SetReaderValue(System.IO.TextReader value)
    {
        if (!(fieldsData is System.IO.TextReader))
        {
            throw new ArgumentException("cannot change value type from " + fieldsData.GetType().GetSimpleName() + " to Reader");
        }

        fieldsData = value;
    }

    /// <summary>
    /// Expert: change the value of this field. See {@link #setStringValue(String)}.
    /// </summary>
    public virtual void SetBytesValue(byte[] value)
    {
        SetBytesValue(new BytesRef(value));
    }

    /// <summary>
    /// Expert: change the value of this field. See {@link #setStringValue(String)}.
    /// 
    /// <p>NOTE: the provided BytesRef is not copied so be sure not to change it until you're done with
    /// this field.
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
    /// Expert: change the value of this field. See {@link #setStringValue(String)}.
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
    /// Expert: change the value of this field. See {@link #setStringValue(String)}.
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
    /// Expert: change the value of this field. See {@link #setStringValue(String)}.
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
    /// Expert: change the value of this field. See {@link #setStringValue(String)}.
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
    /// Expert: change the value of this field. See {@link #setStringValue(String)}.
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
    /// Expert: change the value of this field. See {@link #setStringValue(String)}.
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

    public virtual string Name()
    {
        return name;
    }

    public virtual Number NumericValue()
    {
        if (fieldsData is Number n)
        {
            return n;
        }
        else if(fieldsData is long l)
        {
            return (Number)l;
        }
        else if(fieldsData is int i)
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

    public virtual BytesRef BinaryValue()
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
    /// Returns the {@link FieldType} for this field.
    /// </summary>
    public virtual IndexableFieldType FieldType()
    {
        return type;
    }

    public virtual InvertableType? InvertableType()
    {
        return Lucene.Document.InvertableType.TOKEN_STREAM;
    }

    public virtual TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
    {
        if (FieldType().IndexOptions == IndexOptions.NONE)
        {
            // Not indexed
            return null;
        }

        if (!FieldType().IsTokenized)
        {
            if (StringValue() != null)
            {
                if (!(reuse is StringTokenStream))
                {
                    // lazy init the TokenStream as it is heavy to instantiate
                    // (attributes,...) if not needed
                    reuse = new StringTokenStream();
                }

                ((StringTokenStream)(reuse)).SetValue(StringValue());
                return reuse;
            }
            else if (BinaryValue() != null)
            {
                if (!(reuse is BinaryTokenStream))
                {
                    // lazy init the TokenStream as it is heavy to instantiate
                    // (attributes,...) if not needed
                    reuse = new BinaryTokenStream();
                }

                ((BinaryTokenStream)(reuse)).SetValue(BinaryValue());
                return reuse;
            }
            else
            {
                throw new ArgumentException("Non-Tokenized Fields must have a String value");
            }
        }

        if (TokenStreamValue() != null)
        {
            return TokenStreamValue();
        }
        else if (ReaderValue() != null)
        {
            return analyzer.TokenStream(Name(), ReaderValue());
        }
        else if (StringValue() != null)
        {
            return analyzer.TokenStream(Name(), StringValue());
        }

        throw new ArgumentException("Field must have either TokenStream, String, Reader or Number value; got " + this);
    }

    private sealed class BinaryTokenStream : TokenStream
    {
        private readonly BytesTermAttribute bytesAtt;
        private bool used = true;
        private BytesRef value;
        /// <summary>
        /// Creates a new TokenStream that returns a BytesRef as single token.
        /// 
        /// <p>Warning: Does not initialize the value, you must call {@link #setValue(BytesRef)}
        /// afterwards!
        /// </summary>
        internal BinaryTokenStream()
        {
            bytesAtt = AddAttribute<BytesTermAttribute>(typeof(BytesTermAttribute));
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
        private readonly CharTermAttribute termAttribute;
        private readonly OffsetAttribute offsetAttribute;
        private bool used = true;
        private string value = null;
        /// <summary>
        /// Creates a new TokenStream that returns a String as single token.
        /// 
        /// <p>Warning: Does not initialize the value, you must call {@link #setValue(String)}
        /// afterwards!
        /// </summary>
        internal StringTokenStream()
        {
            termAttribute = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            offsetAttribute = AddAttribute<OffsetAttribute>(typeof(OffsetAttribute));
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
        YES,
        /// <summary>
        /// Do not store the field value in the index.
        /// </summary>
        NO
    }

    public virtual StoredValue StoredValue()
    {
        if (FieldType().IsStored == false)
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
            _ => throw new InvalidOperationException("Cannot store value of type " + fieldsData.GetType())};
    }
}