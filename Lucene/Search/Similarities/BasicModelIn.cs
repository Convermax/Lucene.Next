using static Lucene.Search.Similarities.SimilarityBase;

namespace Lucene.Search.Similarities;

/// <summary>
/// The basic tf-idf model of randomness.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BasicModelIn : BasicModel
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public BasicModelIn()
    {
    }

    public override double Score(BasicStats stats, double tfn, double aeTimes1pTfn)
    {
        long N = stats.GetNumberOfDocuments();
        long n = stats.GetDocFreq();
        double A = Log2((N + 1) / (n + 0.5));
        return A * aeTimes1pTfn * (1 - 1 / (1 + tfn));
    }

    public override Explanation Explain(BasicStats stats, double tfn, double aeTimes1pTfn)
    {
        return Explanation.Match((float)(Score(stats, tfn, aeTimes1pTfn) * (1 + tfn) / aeTimes1pTfn), GetType().GetSimpleName() + ", computed as tfn * log2((N + 1) / (n + 0.5)) from:", Explanation.Match((float)tfn, "tfn, normalized term frequency"), Explanation.Match(stats.GetNumberOfDocuments(), "N, total number of documents with field"), Explanation.Match(stats.GetDocFreq(), "n, number of documents containing term"));
    }

    public override string ToString()
    {
        return "I(n)";
    }
}
