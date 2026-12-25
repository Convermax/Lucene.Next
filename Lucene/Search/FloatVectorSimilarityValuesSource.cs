using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A <see cref="DoubleValuesSource"/> which computes the vector similarity scores between the query vector
/// and the <c>Lucene.Documents.KnnFloatVectorField</c> for documents.
/// </summary>
internal class FloatVectorSimilarityValuesSource : VectorSimilarityValuesSource
{
    private readonly float[] queryVector;
    public FloatVectorSimilarityValuesSource(float[] vector, string fieldName) : base(fieldName)
    {
        this.queryVector = vector;
    }

    protected override IVectorScorer GetScorer(LeafReaderContext ctx)
    {
        FloatVectorValues vectorValues = ctx.Reader().GetFloatVectorValues(fieldName);
        if (vectorValues == null)
        {
            FloatVectorValues.CheckField(ctx.Reader(), fieldName);
            return null;
        }

        return vectorValues.Scorer(queryVector);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(fieldName?.GetHashCode() ?? 0, Arrays.GetHashCode(queryVector));
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null || GetType() != obj.GetType())
            return false;
        FloatVectorSimilarityValuesSource other = (FloatVectorSimilarityValuesSource)obj;
        return Objects.Equals(fieldName, other.fieldName) && Arrays.Equals(queryVector, other.queryVector);
    }

    public override string ToString()
    {
        return "FloatVectorSimilarityValuesSource(fieldName=" + fieldName + " queryVector=" + Arrays.ToString(queryVector) + ")";
    }
}
