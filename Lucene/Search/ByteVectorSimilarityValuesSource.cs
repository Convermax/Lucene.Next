using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A <see cref="DoubleValuesSource"/> which computes the vector similarity scores between the query vector
/// and the <c>Lucene.Documents.KnnByteVectorField</c> for documents.
/// </summary>
internal class ByteVectorSimilarityValuesSource : VectorSimilarityValuesSource
{
    private readonly byte[] queryVector;
    public ByteVectorSimilarityValuesSource(byte[] vector, string fieldName) : base(fieldName)
    {
        this.queryVector = vector;
    }

    protected override IVectorScorer GetScorer(LeafReaderContext ctx)
    {
        ByteVectorValues vectorValues = ctx.Reader().GetByteVectorValues(fieldName);
        if (vectorValues == null)
        {
            ByteVectorValues.CheckField(ctx.Reader(), fieldName);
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
        ByteVectorSimilarityValuesSource other = (ByteVectorSimilarityValuesSource)obj;
        return Objects.Equals(fieldName, other.fieldName) && Arrays.Equals(queryVector, other.queryVector);
    }

    public override string ToString()
    {
        return "ByteVectorSimilarityValuesSource(fieldName=" + fieldName + " queryVector=" + Arrays.ToString(queryVector) + ")";
    }
}
