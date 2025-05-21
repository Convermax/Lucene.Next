using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Index;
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
public sealed class TextField : Org.Apache.Lucene.Document.Field
{
    /// <summary>
    /// Indexed, tokenized, not stored.
    /// </summary>
    public static readonly FieldType TYPE_NOT_STORED = new FieldType();
    /// <summary>
    /// Indexed, tokenized, stored.
    /// </summary>
    public static readonly FieldType TYPE_STORED = new FieldType();
    static TextField()
    {
        TYPE_NOT_STORED.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        TYPE_NOT_STORED.SetTokenized(true);
        TYPE_NOT_STORED.Freeze();
        TYPE_STORED.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
        TYPE_STORED.SetTokenized(true);
        TYPE_STORED.SetStored(true);
        TYPE_STORED.Freeze();
    }

    private readonly StoredValue storedValue;
    /// <summary>
    /// Creates a new un-stored TextField with Reader value.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "reader">reader value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null</exception>
    /// <exception cref = "NullPointerException">if the reader is null</exception>
    public TextField(string name, System.IO.TextReader reader) : base(name, reader, TYPE_NOT_STORED)
    {
        storedValue = null;
    }

    /// <summary>
    /// Creates a new TextField with String value.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "value">string value</param>
    /// <param name = "store">Store.YES if the content should also be stored</param>
    /// <exception cref = "IllegalArgumentException">if the field name or value is null.</exception>
    public TextField(string name, string value, Org.Apache.Lucene.Document.Field.Store store) : base(name, value, store == Store.YES ? TYPE_STORED : TYPE_NOT_STORED)
    {
        if (store == Store.YES)
        {
            storedValue = new StoredValue(value);
        }
        else
        {
            storedValue = null;
        }
    }

    /// <summary>
    /// Creates a new un-stored TextField with TokenStream value.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "stream">TokenStream value</param>
    /// <exception cref = "IllegalArgumentException">if the field name is null.</exception>
    /// <exception cref = "NullPointerException">if the tokenStream is null</exception>
    public TextField(string name, TokenStream stream) : base(name, stream, TYPE_NOT_STORED)
    {
        storedValue = null;
    }

    public override void SetStringValue(string value)
    {
        base.SetStringValue(value);
        if (storedValue != null)
        {
            storedValue.SetStringValue(value);
        }
    }

    public override StoredValue StoredValue()
    {
        return storedValue;
    }
}