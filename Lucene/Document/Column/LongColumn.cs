using static Lucene.Document.Column.LongColumn.NumericKindEnum;
using Lucene.Document;
using Lucene.Index;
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
public abstract class LongColumn : Column
{
    /// <summary>
    /// The numeric interpretation of the column's long values.
    /// </summary>
    public enum NumericKindEnum
    {
        /// <summary>
        /// Type of integer values.
        /// </summary>
        INT,
        /// <summary>
        /// Type of long values.
        /// </summary>
        LONG,
        /// <summary>
        /// Type of float values.
        /// </summary>
        FLOAT,
        /// <summary>
        /// Type of double values.
        /// </summary>
        DOUBLE
    }

    private readonly NumericKindEnum numericKind;
    /// <summary>
    /// Creates a LongColumn with {@link NumericKind#LONG}.
    /// </summary>
    protected LongColumn(string name, IndexableFieldType fieldType, DensityEnum density) : this(name, fieldType, density, NumericKindEnum.LONG)
    {
    }

    /// <summary>
    /// Creates a LongColumn with the given numeric interpretation.
    /// </summary>
    protected LongColumn(string name, IndexableFieldType fieldType, DensityEnum density, NumericKindEnum numericKind) : base(name, fieldType, density)
    {
        this.numericKind = Objects.RequireNonNull(numericKind, "numericKind must not be null");
    }

    /// <summary>
    /// Returns a fresh tuple cursor starting at the beginning of the batch.
    /// </summary>
    public abstract LongTupleCursor Tuples();
    /// <summary>
    /// Returns a fresh values cursor iterating dense long values for doc-ids {@code [0, numDocs)}.
    /// Must be overridden when {@link Column#density()} is {@link Column.Density#DENSE DENSE}; the
    /// default implementation throws {@link UnsupportedOperationException} and is never called for
    /// {@link Column.Density#SPARSE SPARSE} columns.
    /// </summary>
    public virtual LongValuesCursor Values()
    {
        throw new NotSupportedException("values() requires density() == DENSE for column \"" + Name() + "\"");
    }

    /// <summary>
    /// The numeric interpretation of the column's long values.
    /// </summary>
    public NumericKindEnum NumericKind()
    {
        return numericKind;
    }

    /// <summary>
    /// The stored-field variant emitted for this column. The default derives from {@link
    /// #numericKind()} — {@code INT→INTEGER}, {@code LONG→LONG}, {@code FLOAT→FLOAT}, {@code
    /// DOUBLE→DOUBLE} — so a caller that wants the natural numeric variant does not need to override
    /// this method. Only numeric {@link Lucene.document.StoredValue.Type} values are
    /// permitted; non-numeric stored data should use a {@link BinaryColumn}.
    /// </summary>
    public StoredValue.Type StoredType()
    {
        return numericKind switch
        {
            INT => StoredValue.Type.INTEGER,
            LONG => StoredValue.Type.LONG,
            FLOAT => StoredValue.Type.FLOAT,
            DOUBLE => StoredValue.Type.DOUBLE
        };
    }
}