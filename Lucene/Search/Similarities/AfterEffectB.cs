using J2N;

namespace Lucene.Search.Similarities;

public class AfterEffectB : AfterEffect
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public AfterEffectB()
    {
    }

    public override double ScoreTimes1pTfn(BasicStats stats)
    {
        long F = stats.GetTotalTermFreq() + 1;
        long n = stats.GetDocFreq() + 1;
        return (F + 1.0D) / n;
    }

    public override Explanation Explain(BasicStats stats, double tfn)
    {
        return Explanation.Match((float)((ScoreTimes1pTfn(stats) / (1 + tfn))), GetType().GetSimpleName() + ", computed as (F + 1) / (n * (tfn + 1)) from:", Explanation.Match((float)(tfn), "tfn, normalized term frequency"), Explanation.Match(stats.GetTotalTermFreq(), "F, total number of occurrences of term across all documents + 1"), Explanation.Match(stats.GetDocFreq(), "n, number of documents containing term + 1"), Explanation.Match((float)(tfn), "tfn, normalized term frequency"));
    }

    public override string ToString()
    {
        return "B";
    }
}
