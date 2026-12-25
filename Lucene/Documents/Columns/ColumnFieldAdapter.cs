using System.Text;
using Lucene.Analysis;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Documents.Columns;

/// <summary>
/// Lightweight adapter that presents a <see cref="Column"/>'s current cursor value as an <see cref="IIndexableField"/> so it can be fed through the row-oriented indexing pass (stored fields and term
/// inversion). Holds a fresh tuple cursor over the underlying column; one instance is created per
/// column per batch.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class ColumnFieldAdapter : Field
{
    internal ColumnFieldAdapter(string name, IIndexableFieldType fieldType) : base(name, fieldType)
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
            BinaryColumn bc => new BinaryColumnAdapter(bc.Name, bc.FieldType, bc.FieldType.IsStored ? bc.StoredType : (StoredValueType?)null, bc.GetTuples()),
            DictionaryColumn dc => new BinaryColumnAdapter(dc.Name, dc.FieldType, dc.FieldType.IsStored ? dc.StoredType : (StoredValueType?)null, DictionaryCursor(dc.GetTuples(), dc.Dictionary)),
            TokenStreamColumn tsc => new BinaryColumnAdapter(tsc.Name, tsc.FieldType, tsc.GetTuples()),
            _ => throw new ArgumentException("Unknown column type: " + column.GetType().GetName())
        };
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

        public override BytesRef Value => dictionary[ordinals.OrdValue];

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
    private readonly StoredValueType? storedType;
    internal LongColumnAdapter(LongColumn column) : base(column.Name, column.FieldType)
    {
        this.cursor = column.GetTuples();
        if (column.FieldType.IsStored)
        {
            this.storedType = column.StoredType;
            this.reusableStoredValue = NewReusableLongStoredValue(storedType);
        }
        else
        {
            this.storedType = null;
            this.reusableStoredValue = null;
        }
    }

    private static StoredValue NewReusableLongStoredValue(StoredValueType? type)
    {
        return type switch
        {
            StoredValueType.Integer => new StoredValue(0),
            StoredValueType.Long => new StoredValue(0L),
            StoredValueType.Float => new StoredValue(0.0F),
            StoredValueType.Double => new StoredValue(0.0),
            StoredValueType.String or StoredValueType.Binary or StoredValueType.DataInput => throw new InvalidOperationException("rejected by ColumnValidation.validateLongColumn")
        };
    }

    public override int NextDoc()
    {
        return cursor.NextDoc();
    }

    public override Number NumericValue => cursor.LongValue;

    public override StoredValue StoredValue
    {
        get
        {
            if (reusableStoredValue == null)
            {
                return null;
            }

            long raw = cursor.LongValue;
            switch (storedType)
            {
                case StoredValueType.Integer:
                    reusableStoredValue.IntValue = (int)raw;
                    break;
                case StoredValueType.Long:
                    reusableStoredValue.LongValue = raw;
                    break;
                case StoredValueType.Float:
                    reusableStoredValue.FloatValue = NumericUtils.SortableIntToFloat((int)raw);
                    break;
                case StoredValueType.Double:
                    reusableStoredValue.DoubleValue = NumericUtils.SortableLongToDouble(raw);
                    break;
                case StoredValueType.String:
                case StoredValueType.Binary:
                case StoredValueType.DataInput:
                    throw new ArgumentException("rejected by ColumnValidation.validateLongColumn");
            }

            return reusableStoredValue;
        }
    }

    public override InvertableType? InvertableType => null;
}

internal sealed class BinaryColumnAdapter : ColumnFieldAdapter
{
    private readonly ObjectTupleCursor<BytesRef> cursor;
    // Non-null only with a TokenStreamColumn; mutually exclusive with cursor. When set, this
    // adapter feeds the inverter the caller's TokenStream directly instead of decoding bytes
    private readonly ObjectTupleCursor<TokenStream> tokenStreamCursor;
    private readonly StoredValue reusableStoredValue;
    private readonly StoredValueType? storedType;
    private readonly bool tokenized;
    private readonly bool indexed;
    // Cached UTF-8 decode of the cursor's current value. Invalidated on nextDoc()
    private string cachedString;
    internal BinaryColumnAdapter(string name, IIndexableFieldType fieldType, StoredValueType? storedType, ObjectTupleCursor<BytesRef> cursor) : base(name, fieldType)
    {
        this.cursor = cursor;
        this.tokenStreamCursor = null;
        this.tokenized = fieldType.IsTokenized;
        this.indexed = fieldType.IndexOptions != IndexOptions.None;
        this.storedType = storedType;
        this.reusableStoredValue = storedType != null ? NewReusableStoredValue(storedType.Value) : null;
    }

    /// <summary>
    /// Token-stream mode: the column yields a <see cref="Lucene.Analysis.TokenStream"/> per doc for inversion. A <see cref="TokenStreamColumn"/> is validated to be inverted-only, so <c>tokenized</c>/<c>indexed</c> are
    /// always true.
    /// </summary>
    internal BinaryColumnAdapter(string name, IIndexableFieldType fieldType, ObjectTupleCursor<TokenStream> tokenStreamCursor) : base(name, fieldType)
    {
        this.cursor = null;
        this.tokenStreamCursor = tokenStreamCursor;
        this.tokenized = true;
        this.indexed = true;
        this.storedType = null;
        this.reusableStoredValue = null;
    }

    private static StoredValue NewReusableStoredValue(StoredValueType type)
    {
        return type switch
        {
            StoredValueType.String => new StoredValue(""),
            StoredValueType.Binary => new StoredValue(new BytesRef()),
            StoredValueType.Integer or StoredValueType.Long or StoredValueType.Float or StoredValueType.Double or StoredValueType.DataInput => throw new ArgumentException("rejected by ColumnValidation")
        };
    }

    private string DecodedString()
    {
        if (Asserts.Enabled && !(cursor != null))
            throw new InvalidOperationException("decodedString() unreachable in token-stream mode");
        if (cachedString == null)
        {
            BytesRef @ref = cursor.Value;
            cachedString = Encoding.UTF8.GetString(@ref.Bytes, @ref.Offset, @ref.Length);
        }

        return cachedString;
    }

    public override int NextDoc()
    {
        cachedString = null;
        return tokenStreamCursor != null ? tokenStreamCursor.NextDoc() : cursor.NextDoc();
    }

    public override BytesRef BinaryValue => tokenStreamCursor != null ? null : cursor.Value;

    public override string StringValue
    {
        get
        {
            if (tokenStreamCursor != null)
            {
                return null;
            }

            return tokenized ? DecodedString() : null;
        }
    }

    public override StoredValue StoredValue
    {
        get
        {
            if (reusableStoredValue == null)
            {
                return null;
            }

            if (Asserts.Enabled && !(cursor != null))
                throw new InvalidOperationException("storedValue() unreachable in token-stream mode");
            switch (storedType)
            {
                case StoredValueType.String:
                    reusableStoredValue.StringValue = DecodedString();
                    break;
                case StoredValueType.Binary:
                    reusableStoredValue.BinaryValue = cursor.Value;
                    break;
                case StoredValueType.Integer:
                case StoredValueType.Long:
                case StoredValueType.Float:
                case StoredValueType.Double:
                case StoredValueType.DataInput:
                    throw new ArgumentException("rejected by ColumnValidation");
            }

            return reusableStoredValue;
        }
    }

    public override InvertableType? InvertableType
    {
        get
        {
            if (indexed == false)
            {
                return null;
            }

            return tokenized ? Lucene.Documents.InvertableType.TokenStream : Lucene.Documents.InvertableType.Binary;
        }
    }

    public override TokenStream GetTokenStream(Analyzer analyzer, TokenStream reuse)
    {
        if (tokenStreamCursor != null)
        {
            // Caller-supplied token stream: hand it straight to the inverter, bypassing the analyzer.
            return tokenStreamCursor.Value;
        }

        if (tokenized)
        {
            return analyzer.GetTokenStream(Name, StringValue);
        }

        return null;
    }
}
