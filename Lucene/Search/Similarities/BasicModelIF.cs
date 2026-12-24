using static Lucene.Search.Similarities.SimilarityBase;

namespace Lucene.Search.Similarities;

/// <summary>
/// An approximation of the <i>I(n_e)</i> model.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BasicModelIF : BasicModel
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public BasicModelIF()
    {
    }

    public override double Score(BasicStats stats, double tfn, double aeTimes1pTfn)
    {
        long N = stats.GetNumberOfDocuments();
        long F = stats.GetTotalTermFreq();
        double A = Log2(1 + (N + 1) / (F + 0.5));
        return A * aeTimes1pTfn * (1 - 1 / (1 + tfn));
    }

    public override Explanation Explain(BasicStats stats, double tfn, double aeTimes1pTfn)
    {
        return Explanation.Match((float)(Score(stats, tfn, aeTimes1pTfn) * (1 + tfn) / aeTimes1pTfn), GetType().GetSimpleName() + ", computed as " + "tfn * log2(1 + (N + 1) / (F + 0.5)) from:", Explanation.Match((float)tfn, "tfn, normalized term frequency"), Explanation.Match(stats.GetNumberOfDocuments(), "N, total number of documents with field"), Explanation.Match(stats.GetTotalTermFreq(), "F, total number of occurrences of term across all documents"));
    }

    public override string ToString()
    {
        return "I(F)";
    }
}
