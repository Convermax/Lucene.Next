using J2N;
using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A {@link DoubleValuesSource} which computes the vector similarity scores between the query vector
/// and the {@link org.apache.lucene.document.KnnFloat16VectorField} for documents.
/// </summary>
internal class Float16VectorSimilarityValuesSource : VectorSimilarityValuesSource
{
    private readonly short[] queryVector;

    public Float16VectorSimilarityValuesSource(short[] vector, string fieldName) : base(fieldName)
    {
        this.queryVector = vector;
    }

    protected override VectorScorer GetScorer(LeafReaderContext ctx)
    {
        Float16VectorValues vectorValues = ctx.Reader().GetFloat16VectorValues(fieldName);
        if (vectorValues == null)
        {
            Float16VectorValues.CheckField(ctx.Reader(), fieldName);
            return null;
        }

        return vectorValues.Scorer(queryVector);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(fieldName, DummyArrays.GetHashCode(queryVector));
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null || GetType() != obj.GetType())
            return false;
        Float16VectorSimilarityValuesSource other = (Float16VectorSimilarityValuesSource)obj;
        return Objects.Equals(fieldName, other.fieldName) && DummyArrays.Equals(queryVector, other.queryVector);
    }

    public override string ToString()
    {
        return "Float16VectorSimilarityValuesSource(fieldName=" + fieldName + " queryVector=" + DummyArrays.ToString(queryVector) + ")";
    }
}
