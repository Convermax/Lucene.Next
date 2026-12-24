using J2N;
using Lucene.Search;

namespace Lucene.Tests.Search;

public class AssertingScorable : FilterScorable
{
    public AssertingScorable(Scorable @in) : base(@in)
    {
    }

    public override float Score()
    {
        float score = @in.Score();
        // Note: score >= 0 returns false for NaN
        if (Asserts.Enabled && !(score >= 0))
            throw new InvalidOperationException("score=" + score + " for in=" + @in);
        return score;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        @in.SetMinCompetitiveScore(minScore);
    }

    public static Scorable Wrap(Scorable @in)
    {
        if (@in is AssertingScorable || @in is AssertingScorer)
        {
            return @in;
        }

        // If `in` is Scorer, we need to wrap it as a Scorer instead of Scorable because
        // NumericComparator uses the iterator cost of a Scorer in sort optimization.
        if (@in is Scorer scorer)
        {
            return AssertingScorer.Wrap(scorer, true, true);
        }
        else
        {
            return new AssertingScorable(@in);
        }
    }
}
