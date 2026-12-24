namespace Lucene.Search.Similarities;

/// <summary>
/// Computes lambda as <c>totalTermFreq+1 / numberOfDocuments+1</c>.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class LambdaTTF : Lambda
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public LambdaTTF()
    {
    }

    public override float DoLambda(BasicStats stats)
    {
        float lambda = (float)((stats.GetTotalTermFreq() + 1.0) / (stats.GetNumberOfDocuments() + 1.0));
        if (lambda == 1)
        {
            // Distribution SPL cannot work with values of lambda that are equal to 1
            lambda = MathUtils.NextUp(lambda);
        }

        return lambda;
    }

    public override Explanation Explain(BasicStats stats)
    {
        return Explanation.Match(DoLambda(stats), GetType().GetSimpleName() + ", computed as (F + 1) / (N + 1) from:", Explanation.Match(stats.GetTotalTermFreq(), "F, total number of occurrences of term across all documents"), Explanation.Match(stats.GetNumberOfDocuments(), "N, total number of documents with field"));
    }

    public override string ToString()
    {
        return "L";
    }
}
