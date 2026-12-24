using Lucene.Index;

namespace Lucene.Queries.Function.ValueSources;

/// <summary>
/// <c>FloatVectorSimilarityFunction</c> returns a similarity function between two knn vectors
/// with float elements.
/// </summary>
public class FloatVectorSimilarityFunction : VectorSimilarityFunction
{
    public FloatVectorSimilarityFunction(Lucene.Index.VectorSimilarityFunction similarityFunction, ValueSource vector1, ValueSource vector2) : base(similarityFunction, vector1, vector2)
    {
    }

    protected override float Func(int doc, FunctionValues f1, FunctionValues f2)
    {
        var v1 = f1.FloatVectorVal(doc);
        var v2 = f2.FloatVectorVal(doc);
        if (v1 == null || v2 == null)
        {
            return 0.0F;
        }

        if (Asserts.Enabled && !(v1.Length == v2.Length))
            throw new InvalidOperationException("Vectors must have the same length");
        return similarityFunction.Compare(v1, v2);
    }
}
