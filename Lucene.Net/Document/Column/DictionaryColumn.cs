using static Lucene.Util.ByteBlockPool;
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

namespace Lucene.Document.Column;
public abstract class DictionaryColumn : Column
{
    private readonly IList<BytesRef> dictionary;
    /// <summary>
    /// Creates a DictionaryColumn.
    /// </summary>
    /// <param name = "name">the field name</param>
    /// <param name = "fieldType">describes how this field should be indexed</param>
    /// <param name = "density">whether every batch-local doc-id has a value</param>
    /// <param name = "dictionary">the term universe; entries must be non-null and no longer than {@code
    ///     ByteBlockPool.BYTE_BLOCK_SIZE - 2}. Must contain at least one entry. Duplicate entries are
    ///     allowed but incur a minor per-batch cost.</param>
    protected DictionaryColumn(string name, IndexableFieldType fieldType, Density density, IList<BytesRef> dictionary) : base(name, fieldType, density)
    {
        Objects.RequireNonNull(dictionary, "dictionary must not be null");
        if (dictionary.IsEmpty())
        {
            throw new ArgumentException("DictionaryColumn \"" + name + "\": dictionary must not be empty");
        }

        for (int i = 0; i < dictionary.Count; i++)
        {
            BytesRef entry = dictionary[i];
            if (entry == null)
            {
                throw new ArgumentException("DictionaryColumn \"" + name + "\": dictionary entry at index " + i + " is null");
            }

            if (entry.length > (BYTE_BLOCK_SIZE - 2))
            {
                throw new ArgumentException("DictionaryColumn \"" + name + "\": dictionary entry at index " + i + " is too large, must be <= " + (BYTE_BLOCK_SIZE - 2));
            }
        }

        this.dictionary = dictionary;
    }

    /// <summary>
    /// Returns the term dictionary. The list is indexed by ordinal; cursors must produce values in
    /// {@code [0, dictionary().size())}.
    /// </summary>
    public IList<BytesRef> Dictionary()
    {
        return dictionary;
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch. Always available,
    /// regardless of {@link #density()}.
    /// </summary>
    public abstract OrdinalsTupleCursor Tuples();
    /// <summary>
    /// Returns a fresh dense cursor for doc-ids {@code [0, numDocs)}, producing exactly one ordinal
    /// per doc. Must be overridden when {@link #density()} is {@link Column.Density#DENSE DENSE}; the
    /// default implementation throws {@link UnsupportedOperationException} and is never called for
    /// {@link Column.Density#SPARSE SPARSE} columns.
    /// </summary>
    public virtual OrdinalsCursor Values()
    {
        throw new NotSupportedException("values() requires density() == DENSE for column \"" + Name() + "\"");
    }

    /// <summary>
    /// The stored-field type emitted for this column. The default is {@link
    /// org.apache.lucene.document.StoredValue.Type#BINARY}. Only {@link
    /// org.apache.lucene.document.StoredValue.Type#BINARY} and {@link
    /// org.apache.lucene.document.StoredValue.Type#STRING} are supported; subclasses may override to
    /// emit string stored values.
    /// </summary>
    public virtual StoredValue.Type StoredType()
    {
        return StoredValue.Type.BINARY;
    }
}