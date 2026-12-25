using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Documents;

/// <summary>
/// A field that contains a single floating-point numeric vector (or none) for each document. Vectors
/// are dense - that is, every dimension of a vector contains an explicit value, stored packed into
/// an array (of type float[]) whose length is the vector dimension. Values can be retrieved using
/// <see cref="FloatVectorValues"/>, which is a forward-only docID-based iterator and also offers
/// random-access by dense ordinal (not docId). <see cref="VectorSimilarityFunction"/> may be used to
/// compare vectors at query time (for example as part of result ranking). A <see cref="KnnFloatVectorField"/> may be associated with a search similarity function defining the metric used
/// for nearest-neighbor search among vectors of that field.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class KnnFloatVectorField : Field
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

        if (similarityFunction == VectorSimilarityFunction.Cosine && VectorUtil.IsZeroVector(v) == true)
        {
            throw new ArgumentException("zero vector not allowed with cosine similarity function");
        }

        FieldType type = new FieldType();
        type.SetVectorAttributes(dimension, VectorEncoding.Float32, similarityFunction.Value);
        type.Freeze();
        return type;
    }

    /// <summary>
    /// A convenience method for creating a vector field type.
    /// </summary>
    /// <param name="dimension">dimension of vectors</param>
    /// <param name="similarityFunction">a function defining vector proximity.</param>
    /// <exception cref="ArgumentException">if any parameter is null, or has dimension &gt; 1024.</exception>
    public static FieldType CreateFieldType(int dimension, VectorSimilarityFunction similarityFunction)
    {
        FieldType type = new FieldType();
        type.SetVectorAttributes(dimension, VectorEncoding.Float32, similarityFunction);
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
    /// some vector similarities (like <c>VectorSimilarityFunction.DotProduct</c>) require values to
    /// be unit-length, which can be enforced using <c>VectorUtil.L2normalize(float[])</c>.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="vector">value</param>
    /// <param name="similarityFunction">a function defining vector proximity.</param>
    /// <exception cref="ArgumentException">if any parameter is null, or the vector is empty or has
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
    /// <param name="name">field name</param>
    /// <param name="vector">value</param>
    /// <exception cref="ArgumentException">if any parameter is null, or the vector is empty or has
    ///     dimension &gt; 1024.</exception>
    public KnnFloatVectorField(string name, float[] vector) : this(name, vector, VectorSimilarityFunction.Euclidean)
    {
    }

    /// <summary>
    /// Creates a numeric vector field. Fields are single-valued: each document has either one value or
    /// no value. Vectors of a single field share the same dimension and similarity function.
    /// </summary>
    /// <param name="name">field name</param>
    /// <param name="vector">value</param>
    /// <param name="fieldType">field type</param>
    /// <exception cref="ArgumentException">if any parameter is null, or the vector is empty or has
    ///     dimension &gt; 1024.</exception>
    public KnnFloatVectorField(string name, float[] vector, FieldType fieldType) : base(name, fieldType)
    {
        if (fieldType.VectorEncoding() != VectorEncoding.Float32)
        {
            throw new ArgumentException("Attempt to create a vector for field " + name + " using float[] but the field encoding is " + fieldType.VectorEncoding().Name());
        }

        Objects.RequireNonNull(vector, "vector value must not be null");
        if (vector.Length != fieldType.VectorDimension())
        {
            throw new ArgumentException("The number of vector dimensions does not match the field type");
        }

        if (fieldType.VectorSimilarityFunction() == VectorSimilarityFunction.Cosine && VectorUtil.IsZeroVector(vector) == true)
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
        return (float[])fieldsData;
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

        if (type.VectorSimilarityFunction() == VectorSimilarityFunction.Cosine && VectorUtil.IsZeroVector(value))
        {
            throw new ArgumentException("zero vector not allowed with cosine similarity function");
        }

        fieldsData = VectorUtil.CheckFinite(value);
    }
}
