using Lucene.Index;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <c>ByteVectorSimilarityFunction</c> returns a similarity function between two knn vectors
/// with byte elements.
/// </summary>
public class ByteVectorSimilarityFunction : VectorSimilarityFunction
{
    public ByteVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction similarityFunction, ValueSource vector1, ValueSource vector2) : base(similarityFunction, vector1, vector2)
    {
    }

    protected override float Func(int doc, FunctionValues f1, FunctionValues f2)
    {
        var v1 = f1.ByteVectorVal(doc);
        var v2 = f2.ByteVectorVal(doc);
        if (v1 == null || v2 == null)
        {
            return 0.0F;
        }

        if (Asserts.Enabled && !(v1.Length == v2.Length))
            throw new InvalidOperationException("Vectors must have the same length");
        return similarityFunction.Compare(v1, v2);
    }
}
