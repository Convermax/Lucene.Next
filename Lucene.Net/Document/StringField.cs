using Org.Apache.Lucene.Index;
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

namespace Org.Apache.Lucene.Document;
public sealed class StringField : Org.Apache.Lucene.Document.Field
{
    /// <summary>
    /// Indexed, not tokenized, omits norms, indexes DOCS_ONLY, not stored.
    /// </summary>
    public static readonly FieldType TYPE_NOT_STORED = new FieldType();
    /// <summary>
    /// Indexed, not tokenized, omits norms, indexes DOCS_ONLY, stored
    /// </summary>
    public static readonly FieldType TYPE_STORED = new FieldType();
    static StringField()
    {
        TYPE_NOT_STORED.SetOmitNorms(true);
        TYPE_NOT_STORED.SetIndexOptions(IndexOptions.DOCS);
        TYPE_NOT_STORED.SetTokenized(false);
        TYPE_NOT_STORED.Freeze();
        TYPE_STORED.SetOmitNorms(true);
        TYPE_STORED.SetIndexOptions(IndexOptions.DOCS);
        TYPE_STORED.SetStored(true);
        TYPE_STORED.SetTokenized(false);
        TYPE_STORED.Freeze();
    }

    private BytesRef binaryValue;
    private readonly StoredValue storedValue;
    /// <summary>
    /// Creates a new textual StringField, indexing the provided String value as a single token.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">String value</param>
    /// <param name = "stored">Store.YES if the content should also be stored</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public StringField(string name, string value, Org.Apache.Lucene.Document.Field.Store stored) : base(name, value, stored == Store.YES ? TYPE_STORED : TYPE_NOT_STORED)
    {
        binaryValue = new BytesRef(value);
        if (stored == Store.YES)
        {
            storedValue = new StoredValue(value);
        }
        else
        {
            storedValue = null;
        }
    }

    /// <summary>
    /// Creates a new binary StringField, indexing the provided binary (BytesRef) value as a single
    /// token.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">BytesRef value. The provided value is not cloned so you must not change it until
    ///     the document(s) holding it have been indexed.</param>
    /// <param name = "stored">Store.YES if the content should also be stored</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public StringField(string name, BytesRef value, Org.Apache.Lucene.Document.Field.Store stored) : base(name, value, stored == Store.YES ? TYPE_STORED : TYPE_NOT_STORED)
    {
        binaryValue = value;
        if (stored == Store.YES)
        {
            storedValue = new StoredValue(value);
        }
        else
        {
            storedValue = null;
        }
    }

    public override InvertableType InvertableType()
    {
        return InvertableType.BINARY;
    }

    public override BytesRef BinaryValue()
    {
        return binaryValue;
    }

    public override void SetStringValue(string value)
    {
        base.SetStringValue(value);
        binaryValue = new BytesRef(value);
        if (storedValue != null)
        {
            storedValue.SetStringValue(value);
        }
    }

    public override void SetBytesValue(BytesRef value)
    {
        base.SetBytesValue(value);
        binaryValue = value;
        if (storedValue != null)
        {
            storedValue.SetBinaryValue(value);
        }
    }

    public override StoredValue StoredValue()
    {
        return storedValue;
    }
}