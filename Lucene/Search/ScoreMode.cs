namespace Lucene.Search;

/// <summary>
/// Different modes of search.
/// </summary>
public enum ScoreMode
{
    // /**
    //  * Produced scorers will allow visiting all matches and get their score.
    //  */
    // COMPLETE(true, true)
    /// <summary>
    /// Produced scorers will allow visiting all matches and get their score.
    /// </summary>
    Complete,
    // /**
    //  * Produced scorers will allow visiting all matches but scores won't be available.
    //  */
    // CompleteNoScores(true, false)
    /// <summary>
    /// Produced scorers will allow visiting all matches but scores won't be available.
    /// </summary>
    CompleteNoScores,
    // /**
    //  * Produced scorers will optionally allow skipping over non-competitive hits using the {@link
    //  * Scorer#setMinCompetitiveScore(float)} API.
    //  */
    // TopScores(false, true)
    /// <summary>
    /// Produced scorers will optionally allow skipping over non-competitive hits using the <c>Scorer.SetMinCompetitiveScore(float)</c> API.
    /// </summary>
    TopScores,
    // /**
    //  * ScoreMode for top field collectors that can provide their own iterators, to optionally allow to
    //  * skip for non-competitive docs
    //  */
    // TopDocs(false, false)
    /// <summary>
    /// ScoreMode for top field collectors that can provide their own iterators, to optionally allow to
    /// skip for non-competitive docs
    /// </summary>
    TopDocs,
    // /**
    //  * ScoreMode for top field collectors that can provide their own iterators, to optionally allow to
    //  * skip for non-competitive docs. This mode is used when there is a secondary sort by _score.
    //  */
    // TopDocsWithScores(false, true)
    /// <summary>
    /// ScoreMode for top field collectors that can provide their own iterators, to optionally allow to
    /// skip for non-competitive docs. This mode is used when there is a secondary sort by _score.
    /// </summary>
    TopDocsWithScores
    // --------------------
    // TODO enum body members
    // private final boolean needsScores;
    // private final boolean isExhaustive;
    // ScoreMode(boolean isExhaustive, boolean needsScores) {
    //     this.isExhaustive = isExhaustive;
    //     this.needsScores = needsScores;
    // }
    // /**
    //  * Whether this {@link ScoreMode} needs to compute scores.
    //  */
    // public boolean needsScores() {
    //     return needsScores;
    // }
    // /**
    //  * Returns {@code true} if for this {@link ScoreMode} it is necessary to process all documents, or
    //  * {@code false} if is enough to go through top documents only.
    //  */
    // public boolean isExhaustive() {
    //     return isExhaustive;
    // }
    // --------------------
}

public static class ScoreModeUtils
{
    private static Dictionary<ScoreMode, (bool isExhaustive, bool needsScores)> PropMap = new Dictionary<ScoreMode, (bool isExhaustive, bool needsScores)>
    {
         { ScoreMode.Complete, (true, true) },
         { ScoreMode.CompleteNoScores, (true, false) },
         {  ScoreMode.TopScores, (false, true) },
         { ScoreMode.TopDocs, (false, false) },
         {  ScoreMode.TopDocsWithScores, (false, true) }
    };
    /// <summary>
    /// /**
    /// Whether this <see cref="ScoreMode"/> needs to compute scores.
    /// </summary>
    public static bool NeedsScores(this ScoreMode mode)
    {
        return PropMap[mode].needsScores;
    }

    /// <summary>
    /// /**
    /// Returns <c>true</c> if for this <see cref="ScoreMode"/> it is necessary to process all documents, or
    /// <c>false</c> if is enough to go through top documents only.
    /// </summary>
    public static bool IsExhaustive(this ScoreMode mode)
    {
        return PropMap[mode].isExhaustive;
    }
}
