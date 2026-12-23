using static Lucene.Document.StoredValue.Type;
using Lucene.Analysis;
using Lucene.Document;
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

namespace Lucene.Document.Column;
public abstract class ColumnFieldAdapter : Lucene.Document.Field
{
    internal ColumnFieldAdapter(string name, IndexableFieldType fieldType) : base(name, fieldType)
    {
    }

    /// <summary>
    /// Returns an adapter for the given column, dispatching on its concrete type.
    /// </summary>
    public static ColumnFieldAdapter Create(Column column)
    {
        return column switch
        {
            LongColumn lc => new LongColumnAdapter(lc),
            BinaryColumn bc => new BinaryColumnAdapter(bc.Name(), bc.FieldType(), bc.FieldType().IsStored ? bc.StoredType() : (Lucene.Document.StoredValue.Type?)null, bc.Tuples()),
            DictionaryColumn dc => new BinaryColumnAdapter(dc.Name(), dc.FieldType(), dc.FieldType().IsStored ? dc.StoredType() : (Lucene.Document.StoredValue.Type?)null, DictionaryCursor(dc.Tuples(), dc.Dictionary())),
            TokenStreamColumn tsc => new BinaryColumnAdapter(tsc.Name(), tsc.FieldType(), tsc.Tuples()),
            _ => throw new ArgumentException("Unknown column type: " + column.GetType().GetName())};
    }

    private static ObjectTupleCursor<BytesRef> DictionaryCursor(OrdinalsTupleCursor ordinals, IList<BytesRef> dictionary)
    {
        return new AnonymousObjectTupleCursor(ordinals, dictionary);
    }

    private sealed class AnonymousObjectTupleCursor : ObjectTupleCursor<BytesRef>
    {
        public override int NextDoc()
        {
            return ordinals.NextDoc();
        }

        public override BytesRef Value()
        {
            return dictionary[ordinals.OrdValue()];
        }

        private readonly OrdinalsTupleCursor ordinals;
        private readonly IList<BytesRef> dictionary;
        public AnonymousObjectTupleCursor(OrdinalsTupleCursor ordinals, IList<BytesRef> dictionary)
        {
            this.ordinals = ordinals;
            this.dictionary = dictionary;
        }
    }

    /// <summary>
    /// Advances to the next batch-local doc-id with a value.
    /// </summary>
    public abstract int NextDoc();
}

internal sealed class LongColumnAdapter : ColumnFieldAdapter
{
    private readonly LongTupleCursor cursor;
    private readonly StoredValue? reusableStoredValue;
    private readonly StoredValue.Type? storedType;
    internal LongColumnAdapter(LongColumn column) : base(column.Name(), column.FieldType())
    {
        this.cursor = column.Tuples();
        if (column.FieldType().IsStored)
        {
            this.storedType = column.StoredType();
            this.reusableStoredValue = NewReusableLongStoredValue(storedType);
        }
        else
        {
            this.storedType = null;
            this.reusableStoredValue = null;
        }
    }

    private static StoredValue NewReusableLongStoredValue(StoredValue.Type? type)
    {
        return type switch
        {
            INTEGER => new StoredValue(0),
            LONG => new StoredValue(0L),
            FLOAT => new StoredValue(0.0F),
            DOUBLE => new StoredValue(0.0),
            STRING or BINARY or DATA_INPUT => throw new InvalidOperationException("rejected by ColumnValidation.validateLongColumn")};
    }

    public override int NextDoc()
    {
        return cursor.NextDoc();
    }

    public override Number NumericValue()
    {
        return cursor.LongValue();
    }

    public override StoredValue StoredValue()
    {
        if (reusableStoredValue == null)
        {
            return null;
        }

        long raw = cursor.LongValue();
        switch (storedType)
        {
            case INTEGER:
                reusableStoredValue.SetIntValue((int)(raw));
                break;
            case LONG:
                reusableStoredValue.SetLongValue(raw);
                break;
            case FLOAT:
                reusableStoredValue.SetFloatValue(NumericUtils.SortableIntToFloat((int)(raw)));
                break;
            case DOUBLE:
                reusableStoredValue.SetDoubleValue(NumericUtils.SortableLongToDouble(raw));
                break;
            case STRING:
            case BINARY:
            case DATA_INPUT:
                throw new ArgumentException("rejected by ColumnValidation.validateLongColumn");
        }

        return reusableStoredValue;
    }

    public override InvertableType? InvertableType()
    {
        return null;
    }
}

internal sealed class BinaryColumnAdapter : ColumnFieldAdapter
{
    private readonly ObjectTupleCursor<BytesRef> cursor;
    // Non-null only with a TokenStreamColumn; mutually exclusive with cursor. When set, this
    // adapter feeds the inverter the caller's TokenStream directly instead of decoding bytes
    private readonly ObjectTupleCursor<TokenStream> tokenStreamCursor;
    private readonly StoredValue reusableStoredValue;
    private readonly StoredValue.Type? storedType;
    private readonly bool tokenized;
    private readonly bool indexed;
    // Cached UTF-8 decode of the cursor's current value. Invalidated on nextDoc()
    private string cachedString;
    internal BinaryColumnAdapter(string name, IndexableFieldType fieldType, StoredValue.Type? storedType, ObjectTupleCursor<BytesRef> cursor) : base(name, fieldType)
    {
        this.cursor = cursor;
        this.tokenStreamCursor = null;
        this.tokenized = fieldType.IsTokenized;
        this.indexed = fieldType.IndexOptions != IndexOptions.NONE;
        this.storedType = storedType;
        this.reusableStoredValue = storedType != null ? NewReusableStoredValue(storedType.Value) : null;
    }

    /// <summary>
    /// Token-stream mode: the column yields a {@link TokenStream} per doc for inversion. A {@link
    /// TokenStreamColumn} is validated to be inverted-only, so {@code tokenized}/{@code indexed} are
    /// always true.
    /// </summary>
    internal BinaryColumnAdapter(string name, IndexableFieldType fieldType, ObjectTupleCursor<TokenStream> tokenStreamCursor) : base(name, fieldType)
    {
        this.cursor = null;
        this.tokenStreamCursor = tokenStreamCursor;
        this.tokenized = true;
        this.indexed = true;
        this.storedType = null;
        this.reusableStoredValue = null;
    }

    private static StoredValue NewReusableStoredValue(StoredValue.Type type)
    {
        return type switch
        {
            STRING => new StoredValue(""),
            BINARY => new StoredValue(new BytesRef()),
            INTEGER or LONG or FLOAT or DOUBLE or DATA_INPUT => throw new ArgumentException("rejected by ColumnValidation")};
    }

    private string DecodedString()
    {
        if (Asserts.Enabled && !(cursor != null))
            throw new InvalidOperationException("decodedString() unreachable in token-stream mode");
        if (cachedString == null)
        {
            BytesRef @ref = cursor.Value();
            cachedString = Encoding.UTF8.GetString(@ref.bytes, @ref.offset, @ref.length);
        }

        return cachedString;
    }

    public override int NextDoc()
    {
        cachedString = null;
        return tokenStreamCursor != null ? tokenStreamCursor.NextDoc() : cursor.NextDoc();
    }

    public override BytesRef BinaryValue()
    {
        return tokenStreamCursor != null ? null : cursor.Value();
    }

    public override string StringValue()
    {
        if (tokenStreamCursor != null)
        {
            return null;
        }

        return tokenized ? DecodedString() : null;
    }

    public override StoredValue StoredValue()
    {
        if (reusableStoredValue == null)
        {
            return null;
        }

        if (Asserts.Enabled && !(cursor != null))
            throw new InvalidOperationException("storedValue() unreachable in token-stream mode");
        switch (storedType)
        {
            case STRING:
                reusableStoredValue.SetStringValue(DecodedString());
                break;
            case BINARY:
                reusableStoredValue.SetBinaryValue(cursor.Value());
                break;
            case INTEGER:
            case LONG:
            case FLOAT:
            case DOUBLE:
            case DATA_INPUT:
                throw new ArgumentException("rejected by ColumnValidation");
        }

        return reusableStoredValue;
    }

    public override InvertableType? InvertableType()
    {
        if (indexed == false)
        {
            return null;
        }

        return tokenized ? Lucene.Document.InvertableType.TOKEN_STREAM : Lucene.Document.InvertableType.BINARY;
    }

    public override TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
    {
        if (tokenStreamCursor != null)
        {
            // Caller-supplied token stream: hand it straight to the inverter, bypassing the analyzer.
            return tokenStreamCursor.Value();
        }

        if (tokenized)
        {
            return analyzer.TokenStream(Name(), StringValue());
        }

        return null;
    }
}