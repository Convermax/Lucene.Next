using Lucene.Index;

namespace Lucene.Documents.Columns;

/// <summary>
/// <para>
/// Wraps the cursor of a DENSE <c>VectorColumn</c> and validates every vector as the vectors writer
/// consumes it, applying the same checks as the tuple-cursor path: dimension, non-finite values, and
/// zero vectors with COSINE.
/// </para>
/// <para>
/// Validation travels with the cursor rather than running inline in the indexing chain because
/// dense vectors are handed to <c>Lucene.Codecs.KnnFieldVectorsWriter.AddDenseValues</c>, which is implemented by pluggable
/// codecs; the indexing chain cannot rely on each codec to validate. Wrapping keeps validation to a
/// single pass over the data, however the writer consumes it.
/// </para>
/// <para>
/// Vectors returned by <c>Next()</c> are checked for dimension and value. Vectors produced by
/// <c>Fill</c> are checked in place in the writer's buffer; their per-vector length is the
/// responsibility of the wrapped cursor's <c>fill</c>.
/// </para>
/// </summary>
/// <remarks>
/// <para>"&gt;the vector array type</para>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// </remarks>
public abstract class ValidatingVectorValuesCursor<T> : VectorValuesCursor<T>
{
    private readonly VectorColumn column;
    private readonly VectorValuesCursor<T> @in;
    private int consumed;

    private ValidatingVectorValuesCursor(VectorColumn column, VectorValuesCursor<T> @in) : base(@in.Size(), @in.Dimension())
    {
        this.column = column;
        this.@in = @in;
    }

    /// <summary>
    /// Wraps a <c>byte[]</c> cursor for a <c>Lucene.Index.VectorEncoding.BYTE</c> field.
    /// </summary>
    public static ValidatingVectorValuesCursor<byte[]> OfBytes(VectorColumn column, VectorValuesCursor<byte[]> @in, VectorSimilarityFunction similarityFunction)
    {
        return new AnonymousValidatingVectorValuesCursor(column, similarityFunction, @in);
    }

    private sealed class AnonymousValidatingVectorValuesCursor(VectorColumn column, VectorSimilarityFunction similarityFunction, VectorValuesCursor<byte[]> @in) : ValidatingVectorValuesCursor<byte[]>(column, @in)
    {
        internal override int Length(byte[] vector)
        {
            return vector.Length;
        }

        internal override void CheckValue(byte[] data, int offset, int batchDocID)
        {
            ColumnValidation.CheckByteVectorValue(column, data, offset, Dimension(), similarityFunction, batchDocID);
        }
    }

    /// <summary>
    /// Wraps a <c>short[]</c> cursor for a <c>Lucene.Index.VectorEncoding.FLOAT16</c>
    /// field.
    /// </summary>
    public static ValidatingVectorValuesCursor<short[]> OfFloat16s(VectorColumn column, VectorValuesCursor<short[]> @in, VectorSimilarityFunction similarityFunction)
    {
        return new AnonymousValidatingVectorValuesCursor1(column, similarityFunction, @in);
    }

    private sealed class AnonymousValidatingVectorValuesCursor1(VectorColumn column, VectorSimilarityFunction similarityFunction, VectorValuesCursor<short[]> @in) : ValidatingVectorValuesCursor<short[]>(column, @in)
    {
        internal override int Length(short[] vector)
        {
            return vector.Length;
        }

        internal override void CheckValue(short[] data, int offset, int batchDocID)
        {
            ColumnValidation.CheckFloat16VectorValue(column, data, offset, Dimension(), similarityFunction, batchDocID);
        }
    }

    /// <summary>
    /// Wraps a <c>float[]</c> cursor for a <c>Lucene.Index.VectorEncoding.FLOAT32</c>
    /// field.
    /// </summary>
    public static ValidatingVectorValuesCursor<float[]> OfFloats(VectorColumn column, VectorValuesCursor<float[]> @in, VectorSimilarityFunction similarityFunction)
    {
        return new AnonymousValidatingVectorValuesCursor2(column, similarityFunction, @in);
    }

    private sealed class AnonymousValidatingVectorValuesCursor2(VectorColumn column, VectorSimilarityFunction similarityFunction, VectorValuesCursor<float[]> @in) : ValidatingVectorValuesCursor<float[]>(column, @in)
    {
        internal override int Length(float[] vector)
        {
            return vector.Length;
        }

        internal override void CheckValue(float[] data, int offset, int batchDocID)
        {
            ColumnValidation.CheckFloatVectorValue(column, data, offset, Dimension(), similarityFunction, batchDocID);
        }
    }

    internal abstract int Length(T vector);

    internal abstract void CheckValue(T data, int offset, int batchDocID);

    /// <summary>
    /// Number of vectors consumed so far through <see cref="Next()"/> and <see cref="Fill"/>.
    /// </summary>
    public virtual int Consumed()
    {
        return consumed;
    }

    private void CheckRemaining(int count)
    {
        if (count < 0 || count > Size() - consumed)
        {
            throw new InvalidOperationException("cannot consume " + count + " vectors from dense column \"" + column.Name() + "\": " + consumed + " of " + Size() + " already consumed");
        }
    }

    public override T Next()
    {
        CheckRemaining(1);
        T vector = @in.Next();
        ColumnValidation.CheckVectorDimension(column, Length(vector), Dimension(), consumed);
        CheckValue(vector, 0, consumed);
        consumed++;
        return vector;
    }

    public override void Fill(T dst, int dstOffset, int count)
    {
        CheckRemaining(count);
        @in.Fill(dst, dstOffset, count);
        int dimension = Dimension();
        for (int i = 0; i < count; i++)
        {
            CheckValue(dst, dstOffset + i * dimension, consumed + i);
        }

        consumed += count;
    }
}
