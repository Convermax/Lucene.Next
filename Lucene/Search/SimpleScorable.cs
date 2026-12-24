namespace Lucene.Search;

/// <summary>
/// Simplest implementation of <see cref="Scorable"/>, implemented via simple getters and setters.
/// </summary>
internal sealed class SimpleScorable : Scorable
{
    internal float score;
    internal float minCompetitiveScore;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SimpleScorable()
    {
    }

    public override float Score()
    {
        return score;
    }

    /// <summary>
    /// Set the score.
    /// </summary>
    public void SetScore(float score)
    {
        this.score = score;
    }

    /// <summary>
    /// Get the min competitive score.
    /// </summary>
    public float MinCompetitiveScore()
    {
        return minCompetitiveScore;
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        minCompetitiveScore = minScore;
    }
}
