using Lucene.Index;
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
public class KnnFloatVectorField : Lucene.Document.Field
{
    private static FieldType CreateType(float[] v, VectorSimilarityFunction? similarityFunction)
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

        if (similarityFunction == VectorSimilarityFunction.COSINE && VectorUtil.IsZeroVector(v) == true)
        {
            throw new ArgumentException("zero vector not allowed with cosine similarity function");
        }

        FieldType type = new FieldType();
        type.SetVectorAttributes(dimension, VectorEncoding.FLOAT32, similarityFunction.Value);
        type.Freeze();
        return type;
    }

    /// <summary>
    /// A convenience method for creating a vector field type.
    /// </summary>
    /// <param name = "dimension">dimension of vectors</param>
    /// <param name = "similarityFunction">a function defining vector proximity.</param>
    /// <exception cref = "IllegalArgumentException">if any parameter is null, or has dimension &gt; 1024.</exception>
    public static FieldType CreateFieldType(int dimension, VectorSimilarityFunction similarityFunction)
    {
        FieldType type = new FieldType();
        type.SetVectorAttributes(dimension, VectorEncoding.FLOAT32, similarityFunction);
        type.Freeze();
        return type;
    }

    /// <summary>
    /// Create a new vector query for the provided field targeting the float vector
    /// </summary>
    /// <param name = "field">The field to query</param>
    /// <param name = "queryVector">The float vector target</param>
    /// <param name = "k">The number of nearest neighbors to gather</param>
    /// <returns>A new vector query</returns>
    public static Query NewVectorQuery(string field, float[] queryVector, int k)
    {
        return new KnnFloatVectorQuery(field, queryVector, k);
    }

    /// <summary>
    /// Creates a numeric vector field. Fields are single-valued: each document has either one value or
    /// no value. Vectors of a single field share the same dimension and similarity function. Note that
    /// some vector similarities (like {@link VectorSimilarityFunction#DOT_PRODUCT}) require values to
    /// be unit-length, which can be enforced using {@link VectorUtil#l2normalize(float[])}.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "vector">value</param>
    /// <param name = "similarityFunction">a function defining vector proximity.</param>
    /// <exception cref = "IllegalArgumentException">if any parameter is null, or the vector is empty or has
    ///     dimension &gt; 1024.</exception>
    public KnnFloatVectorField(string name, float[] vector, VectorSimilarityFunction? similarityFunction) : base(name, CreateType(vector, similarityFunction))
    {
        // null check done above
        fieldsData = VectorUtil.CheckFinite(vector);
    }

    /// <summary>
    /// Creates a numeric vector field with the default EUCLIDEAN_HNSW (L2) similarity. Fields are
    /// single-valued: each document has either one value or no value. Vectors of a single field share
    /// the same dimension and similarity function.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "vector">value</param>
    /// <exception cref = "IllegalArgumentException">if any parameter is null, or the vector is empty or has
    ///     dimension &gt; 1024.</exception>
    public KnnFloatVectorField(string name, float[] vector) : this(name, vector, VectorSimilarityFunction.EUCLIDEAN)
    {
    }

    /// <summary>
    /// Creates a numeric vector field. Fields are single-valued: each document has either one value or
    /// no value. Vectors of a single field share the same dimension and similarity function.
    /// </summary>
    /// <param name = "name">field name</param>
    /// <param name = "vector">value</param>
    /// <param name = "fieldType">field type</param>
    /// <exception cref = "IllegalArgumentException">if any parameter is null, or the vector is empty or has
    ///     dimension &gt; 1024.</exception>
    public KnnFloatVectorField(string name, float[] vector, FieldType fieldType) : base(name, fieldType)
    {
        if (fieldType.VectorEncoding() != VectorEncoding.FLOAT32)
        {
            throw new ArgumentException("Attempt to create a vector for field " + name + " using float[] but the field encoding is " + fieldType.VectorEncoding());
        }

        Objects.RequireNonNull(vector, "vector value must not be null");
        if (vector.Length != fieldType.VectorDimension())
        {
            throw new ArgumentException("The number of vector dimensions does not match the field type");
        }

        if (fieldType.VectorSimilarityFunction() == VectorSimilarityFunction.COSINE && VectorUtil.IsZeroVector(vector) == true)
        {
            throw new ArgumentException("zero vector not allowed with cosine similarity configured in field type");
        }

        fieldsData = VectorUtil.CheckFinite(vector);
    }

    /// <summary>
    /// Return the vector value of this field
    /// </summary>
    public virtual float[] VectorValue()
    {
        return (float[])(fieldsData);
    }

    /// <summary>
    /// Set the vector value of this field
    /// </summary>
    /// <param name = "value">the value to set; must not be null, and length must match the field type</param>
    public virtual void SetVectorValue(float[] value)
    {
        if (value == null)
        {
            throw new ArgumentException("value must not be null");
        }

        if (value.Length != type.VectorDimension())
        {
            throw new ArgumentException("value length " + value.Length + " must match field dimension " + type.VectorDimension());
        }

        if (type.VectorSimilarityFunction() == VectorSimilarityFunction.COSINE && VectorUtil.IsZeroVector(value))
        {
            throw new ArgumentException("zero vector not allowed with cosine similarity function");
        }

        fieldsData = VectorUtil.CheckFinite(value);
    }
}