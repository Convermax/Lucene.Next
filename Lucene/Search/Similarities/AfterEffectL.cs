using J2N;

namespace Lucene.Search.Similarities;

public class AfterEffectL : AfterEffect
{
    /// <summary>
    /// Sole constructor: parameter-free
    /// </summary>
    public AfterEffectL()
    {
    }

    public override double ScoreTimes1pTfn(BasicStats stats)
    {
        return 1.0;
    }

    public override Explanation Explain(BasicStats stats, double tfn)
    {
        return Explanation.Match((float)((ScoreTimes1pTfn(stats) / (1 + tfn))), GetType().GetSimpleName() + ", computed as 1 / (tfn + 1) from:", Explanation.Match((float)(tfn), "tfn, normalized term frequency"));
    }

    public override string ToString()
    {
        return "L";
    }
}
