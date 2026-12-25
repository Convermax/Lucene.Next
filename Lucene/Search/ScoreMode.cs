namespace Lucene.Search;

/// <summary>
/// Different modes of search.
/// </summary>
public enum ScoreMode
{
    /// <summary>
    /// Produced scorers will allow visiting all matches and get their score.
    /// </summary>
    Complete,
    /// <summary>
    /// Produced scorers will allow visiting all matches but scores won't be available.
    /// </summary>
    CompleteNoScores,
    /// <summary>
    /// Produced scorers will optionally allow skipping over non-competitive hits using the <c>Scorer.SetMinCompetitiveScore(float)</c> API.
    /// </summary>
    TopScores,
    /// <summary>
    /// ScoreMode for top field collectors that can provide their own iterators, to optionally allow to
    /// skip for non-competitive docs
    /// </summary>
    TopDocs,
    /// <summary>
    /// ScoreMode for top field collectors that can provide their own iterators, to optionally allow to
    /// skip for non-competitive docs. This mode is used when there is a secondary sort by _score.
    /// </summary>
    TopDocsWithScores
}

public static class ScoreModeExtensions
{
    extension(ScoreMode mode)
    {
        /// <summary>
        /// Whether this <see cref="ScoreMode"/> needs to compute scores.
        /// </summary>
        public bool NeedsScores => mode is ScoreMode.Complete or ScoreMode.TopScores or ScoreMode.TopDocsWithScores;

        /// <summary>
        /// Returns <c>true</c> if for this <see cref="ScoreMode"/> it is necessary to process all documents, or
        /// <c>false</c> if is enough to go through top documents only.
        /// </summary>
        public bool IsExhaustive => mode is ScoreMode.Complete or ScoreMode.CompleteNoScores;
    }
}
