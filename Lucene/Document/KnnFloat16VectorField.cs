using static Lucene.Document.ShapeField;
using Lucene.Geo;
using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Search;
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

namespace Lucene.Document;
/// <summary>
/// A field that contains a single float16 numeric vector (or none) for each document. Vectors are
/// dense - that is, every dimension of a vector contains an explicit value, stored packed into an
/// array (of type short[]) whose length is the vector dimension. Values can be retrieved using
/// {@link Float16VectorValues}, which is a forward-only docID-based iterator and also offers
/// random-access by dense ordinal (not docId). {@link VectorSimilarityFunction} may be used to
/// compare vectors at query time (for example as part of result ranking). A {@link
/// KnnFloat16VectorField} is associated with a search similarity function defining the metric used
/// for nearest-neighbor search among vectors of that field.
/// </summary>
/// <remarks>@lucene.experimental</remarks>
public class KnnFloat16VectorField : Lucene.Document.Field
{
    private static FieldType CreateType(short[] v, VectorSimilarityFunction similarityFunction)
    {
        if (v == null)
        {
            throw new ArgumentException("vector value must not be null");
        }

        int dimension = v.Length;
        if (dimension == 0)
        {
            throw new ArgumentException("cannot index an empty vector");
        }

        if (similarityFunction == null)
        {
            throw new ArgumentException("similarity function must not be null");
        }

        if (similarityFunction == VectorSimilarityFunction.COSINE && VectorUtil.IsZeroVectorFloat16(v))
        {
            throw new ArgumentException("zero vector not allowed with cosine similarity function");
        }

        FieldType type = new FieldType();
        type.SetVectorAttributes(dimension, VectorEncoding.FLOAT16, similarityFunction);
        type.Freeze();
        return type;
    }

    /// <summary>
    /// Creates a numeric vector field. Fields are single-valued: each document has either one value or
    /// no value. Vectors of a single field share the same dimension and similarity function.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "vector">value</param>
    /// <param name = "similarityFunction">a function defining vector proximity.</param>
    /// <exception cref = "IllegalArgumentException">if any parameter is null, or the vector is empty</exception>
    public KnnFloat16VectorField(string name, short[] vector, VectorSimilarityFunction similarityFunction) : base(name, CreateType(vector, similarityFunction))
    {
        fieldsData = VectorUtil.CheckFiniteFloat16(vector); // null check done above
    }

    /// <summary>
    /// Return the vector value of this field
    /// </summary>
    public virtual short[] VectorValue()
    {
        return (short[])fieldsData;
    }

    /// <summary>
    /// Set the vector value of this field
    /// </summary>
    /// <param name = "value">the value to set; must not be null, and length must match the field type</param>
    public virtual void SetVectorValue(short[] value)
    {
        if (value == null)
        {
            throw new ArgumentException("value must not be null");
        }

        if (value.Length != type.VectorDimension())
        {
            throw new ArgumentException("value length " + value.Length + " must match field dimension " + type.VectorDimension());
        }

        if (type.VectorSimilarityFunction() == VectorSimilarityFunction.COSINE && VectorUtil.IsZeroVectorFloat16(value))
        {
            throw new ArgumentException("zero vector not allowed with cosine similarity function");
        }

        fieldsData = VectorUtil.CheckFiniteFloat16(value);
    }
}
