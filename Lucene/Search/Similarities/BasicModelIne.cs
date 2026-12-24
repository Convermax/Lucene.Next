using static Lucene.Search.Similarities.SimilarityBase;

namespace Lucene.Search.Similarities;

/// <summary>
/// Tf-idf model of randomness, based on a mixture of Poisson and inverse document frequency.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BasicModelIne : BasicModel
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public BasicModelIne()
    {
    }

    public override double Score(BasicStats stats, double tfn, double aeTimes1pTfn)
    {
        long N = stats.GetNumberOfDocuments();
        long F = stats.GetTotalTermFreq();
        double ne = N * (1 - Math.Pow((N - 1) / (double)N, (double)F));
        double A = Log2((N + 1) / (ne + 0.5));
        return A * aeTimes1pTfn * (1 - 1 / (1 + tfn));
    }

    public override Explanation Explain(BasicStats stats, double tfn, double aeTimes1pTfn)
    {
        double F = stats.GetTotalTermFreq();
        double N = stats.GetNumberOfDocuments();
        double ne = N * (1 - Math.Pow((N - 1) / N, F));
        Explanation explNe = Explanation.Match((float)ne, "ne, computed as N * (1 - Math.pow((N - 1) / N, F)) from:", Explanation.Match((float)F, "F, total number of occurrences of term across all docs"), Explanation.Match((float)N, "N, total number of documents with field"));
        return Explanation.Match((float)(Score(stats, tfn, aeTimes1pTfn) * (1 + tfn) / aeTimes1pTfn), GetType().GetSimpleName() + ", computed as " + "tfn * log2((N + 1) / (ne + 0.5)) from:", Explanation.Match((float)tfn, "tfn, normalized term frequency"), explNe);
    }

    public override string ToString()
    {
        return "I(ne)";
    }
}
