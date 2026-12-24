namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Implements the <i>Divergence from Independence (DFI)</i> model based on Chi-square statistics
/// (i.e., standardized Chi-squared distance from independence in term frequency tf).
/// </para>
/// <para>
/// DFI is both parameter-free and non-parametric:
/// </para>
/// <list type="bullet">
/// <item><description>parameter-free: it does not require any parameter tuning or training.</description></item>
/// <item><description>non-parametric: it does not make any assumptions about word frequency distributions on
///       document collections.</description></item>
/// </list>
/// <para>
/// It is highly recommended <b>not</b> to remove stopwords (very common terms: the, of, and, to,
/// a, in, for, is, on, that, etc) with this similarity.
/// </para>
/// <para>
/// For more information see: <see href="http://dx.doi.org/10.1007/s10791-013-9225-4">A
/// nonparametric term weighting method for information retrieval based on measuring the divergence
/// from independence</see>
/// </para>
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>See <c>Lucene.Search.Similarities.IndependenceStandardized</c></para>
/// <para>See <c>Lucene.Search.Similarities.IndependenceSaturated</c></para>
/// <para>See <c>Lucene.Search.Similarities.IndependenceChiSquared</c></para>
/// </remarks>
public class DFISimilarity : SimilarityBase
{
    private readonly Independence independence;
    /// <summary>
    /// Create DFI with the specified divergence from independence measure and using default
    /// discountOverlaps value
    /// </summary>
    /// <param name = "independenceMeasure">measure of divergence from independence</param>
    public DFISimilarity(Independence independenceMeasure) : this(independenceMeasure, true)
    {
    }

    /// <summary>
    /// Create DFI with the specified parameters
    /// </summary>
    /// <param name = "independenceMeasure">measure of divergence from independence</param>
    /// <param name = "discountOverlaps">true if overlap tokens should not impact document length for scoring.</param>
    public DFISimilarity(Independence independenceMeasure, bool discountOverlaps) : base(discountOverlaps)
    {
        this.independence = independenceMeasure;
    }

    protected internal override double Score(BasicStats stats, double freq, double docLen)
    {
        double expected = (stats.GetTotalTermFreq() + 1) * docLen / (stats.GetNumberOfFieldTokens() + 1);
        // if the observed frequency is less than or equal to the expected value, then return zero.
        if (freq <= expected)
            return 0;
        double measure = independence.Score(freq, expected);
        return stats.GetBoost() * Log2(measure + 1);
    }

    /// <summary>
    /// Returns the measure of independence
    /// </summary>
    public virtual Independence GetIndependence()
    {
        return independence;
    }

    protected internal override Explanation Explain(BasicStats stats, Explanation freq, double docLen)
    {
        double expected = (stats.GetTotalTermFreq() + 1) * docLen / (stats.GetNumberOfFieldTokens() + 1);
        if (freq.GetValue().DoubleValue() <= expected)
        {
            return Explanation.Match((float)0, "score(" + GetType().GetSimpleName() + ", freq=" + freq.GetValue() + "), equals to 0");
        }

        Explanation explExpected = Explanation.Match((float)expected, "expected, computed as (F + 1) * dl / (T + 1) from:", Explanation.Match(stats.GetTotalTermFreq(), "F, total number of occurrences of term across all docs"), Explanation.Match((float)docLen, "dl, length of field"), Explanation.Match(stats.GetNumberOfFieldTokens(), "T, total number of tokens in the field"));
        double measure = independence.Score(freq.GetValue().DoubleValue(), expected);
        Explanation explMeasure = Explanation.Match((float)measure, "measure, computed as independence.score(freq, expected) from:", freq, explExpected);
        return Explanation.Match((float)Score(stats, freq.GetValue().DoubleValue(), docLen), "score(" + GetType().GetSimpleName() + ", freq=" + freq.GetValue() + "), computed as boost * log2(measure + 1) from:", Explanation.Match((float)stats.GetBoost(), "boost, query boost"), explMeasure);
    }

    public override string ToString()
    {
        return "DFI(" + independence + ")";
    }
}
