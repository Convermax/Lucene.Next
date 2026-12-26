namespace Lucene.Search.Join;

/// <summary>
/// How to aggregate multiple child hit scores into a single parent score.
/// </summary>
public enum ScoreMode
{
    /// <summary>
    /// Do no scoring.
    /// </summary>
    None, /** Parent hit's score is the average of all child scores. */ Avg, /** Parent hit's score is the max of all child scores. */ Max, /** Parent hit's score is the sum of all child scores. */ Total, /** Parent hit's score is the min of all child scores. */ Min
}
