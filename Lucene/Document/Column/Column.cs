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
public abstract class Column
{
    /// <summary>
    /// Whether a column has a value for every document in the batch. This is a contract the column
    /// asserts up-front so the indexing chain can pick the right code path without probing the data.
    /// </summary>
    public enum DensityEnum
    {
        /// <summary>
        /// The column has a value for every batch-local doc-id in {@code [0, numDocs)}, in order.
        /// </summary>
        DENSE,
        /// <summary>
        /// The column may be missing values or have multiple values for some doc-ids.
        /// </summary>
        SPARSE
    }

    private readonly string name;
    private readonly IndexableFieldType fieldType;
    private readonly DensityEnum density;
    /// <summary>
    /// Creates a Column with the given field name, type, and density.
    /// </summary>
    /// <param name = "name">the field name</param>
    /// <param name = "fieldType">describes how this field should be indexed</param>
    /// <param name = "density">whether this column has a value for every document in the batch</param>
    protected Column(string name, IndexableFieldType fieldType, DensityEnum density)
    {
        this.name = Objects.RequireNonNull(name, "field name must not be null");
        this.fieldType = Objects.RequireNonNull(fieldType, "field type must not be null");
        this.density = Objects.RequireNonNull(density, "density must not be null");
    }

    /// <summary>
    /// Returns the field name.
    /// </summary>
    public virtual string Name()
    {
        return name;
    }

    /// <summary>
    /// Returns the field type describing how this field is indexed.
    /// </summary>
    public virtual IndexableFieldType FieldType()
    {
        return fieldType;
    }

    /// <summary>
    /// Returns the density of this column (whether every doc has a value).
    /// </summary>
    public virtual DensityEnum Density()
    {
        return density;
    }
}