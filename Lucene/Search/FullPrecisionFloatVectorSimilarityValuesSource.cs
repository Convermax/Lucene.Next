using J2N;
using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A {@link DoubleValuesSource} that computes vector similarity between a query vector and the raw
/// full-precision vectors indexed in the provided {@link
/// org.apache.lucene.document.KnnFloatVectorField} in documents.
/// </summary>
public class FullPrecisionFloatVectorSimilarityValuesSource : AbstractFullPrecisionVectorSimilarityValuesSource
{
    private readonly float[] queryVector;

    /// <summary>
    /// Creates a {@link DoubleValuesSource} that returns the vector similarity score between the
    /// provided query vector and the field for documents.
    /// </summary>
    /// <param name = "vector">the query vector</param>
    /// <param name = "fieldName">the field name of the {@link org.apache.lucene.document.KnnFloatVectorField}</param>
    /// <param name = "vectorSimilarityFunction">the vector similarity function to use</param>
    public FullPrecisionFloatVectorSimilarityValuesSource(float[] vector, string fieldName, VectorSimilarityFunction? vectorSimilarityFunction) : base(fieldName, vectorSimilarityFunction)
    {
        this.queryVector = vector;
    }

    /// <summary>
    /// Creates a {@link DoubleValuesSource} that returns the vector similarity score between the
    /// provided query vector and the field for documents, using the similarity function configured for
    /// the field.
    /// </summary>
    /// <param name = "vector">the query vector</param>
    /// <param name = "fieldName">the field name of the {@link org.apache.lucene.document.KnnFloatVectorField}</param>
    public FullPrecisionFloatVectorSimilarityValuesSource(float[] vector, string fieldName) : this(vector, fieldName, null)
    {
    }

    protected override KnnVectorValues GetVectorValues(LeafReaderContext ctx)
    {
        return ctx.Reader().GetFloatVectorValues(fieldName);
    }

    protected override void CheckField(LeafReaderContext ctx)
    {
        FloatVectorValues.CheckField(ctx.Reader(), fieldName);
    }

    protected override int QueryDimension()
    {
        return queryVector.Length;
    }

    protected override VectorScorer FullPrecisionRescorer(KnnVectorValues vectorValues)
    {
        return ((FloatVectorValues)vectorValues).Rescorer(queryVector);
    }

    protected override double CompareToQuery(KnnVectorValues vectorValues, int ord)
    {
        return vectorSimilarityFunction.Value.Compare(queryVector, ((FloatVectorValues)vectorValues).VectorValue(ord));
    }

    public override int GetHashCode()
    {
        return Objects.Hash(fieldName, DummyArrays.GetHashCode(queryVector), vectorSimilarityFunction);
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null || GetType() != obj.GetType())
            return false;
        FullPrecisionFloatVectorSimilarityValuesSource other = (FullPrecisionFloatVectorSimilarityValuesSource)obj;
        return Objects.Equals(fieldName, other.fieldName) && Objects.Equals(vectorSimilarityFunction, other.vectorSimilarityFunction) && DummyArrays.Equals(queryVector, other.queryVector);
    }

    public override string ToString()
    {
        return "FullPrecisionFloatVectorSimilarityValuesSource(fieldName=" + fieldName + " vectorSimilarityFunction=" + (vectorSimilarityFunction?.ToString() ?? "null") + " queryVector=" + DummyArrays.ToString(queryVector) + ")";
    }
}
