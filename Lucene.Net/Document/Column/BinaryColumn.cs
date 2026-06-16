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
public abstract class BinaryColumn : Column
{
    /// <summary>
    /// Creates a BinaryColumn with the given field name, type, and density.
    /// </summary>
    protected BinaryColumn(string name, IndexableFieldType fieldType, Density density) : base(name, fieldType, density)
    {
    }

    /// <summary>
    /// The {@link org.apache.lucene.document.StoredValue.Type} to emit when this column is written to
    /// stored fields. The default is {@link org.apache.lucene.document.StoredValue.Type#BINARY}. Only
    /// {@link org.apache.lucene.document.StoredValue.Type#BINARY} and {@link
    /// org.apache.lucene.document.StoredValue.Type#STRING} are supported; numeric stored types require
    /// {@link LongColumn}.
    /// </summary>
    public virtual StoredValue.Type StoredType()
    {
        return StoredValue.Type.BINARY;
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract ObjectTupleCursor<BytesRef> Tuples();
    /// <summary>
    /// Returns a fresh values cursor iterating dense binary values for doc-ids {@code [0, numDocs)}.
    /// Must be overridden when {@link Column#density()} is {@link Column.Density#DENSE DENSE}; the
    /// default implementation throws {@link UnsupportedOperationException} and is never called for
    /// {@link Column.Density#SPARSE SPARSE} columns.
    /// </summary>
    public virtual BytesRefValuesCursor Values()
    {
        throw new NotSupportedException("values() requires density() == DENSE for column \"" + Name() + "\"");
    }
}