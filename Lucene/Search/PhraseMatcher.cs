namespace Lucene.Search;

/// <summary>
/// <para>
/// Base class for exact and sloppy phrase matching
/// </para>
/// <para>
/// To find matches on a document, first advance <c>Approximation</c> to the relevant document,
/// then call <c>ResetPositions()</c>. Clients can then call <c>NextMatch()</c> to iterate over
/// the matches
/// </para>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class PhraseMatcher
{
    private readonly float matchCost;
    internal PhraseMatcher(float matchCost)
    {
        this.matchCost = matchCost;
    }

    /// <summary>
    /// Approximation that only matches documents that have all terms.
    /// </summary>
    internal abstract DocIdSetIterator Approximation();
    /// <summary>
    /// Approximation that is aware of impacts.
    /// </summary>
    internal abstract ImpactsDISI ImpactsApproximation();
    /// <summary>
    /// <para>
    /// An upper bound on the number of possible matches on this document.
    /// </para>
    /// <para>
    /// This may be called before <see cref="ResetPositions()"/> to enable early termination of
    /// non-competitive documents in <see cref="ScoreMode.TOP_SCORES"/> mode, as long as the <see cref="Approximation()"/> has been advanced to the target document. Implementations must lazily load
    /// any required state (e.g. term frequencies) on first access per document.
    /// </para>
    /// </summary>
    internal abstract float MaxFreq();
    /// <summary>
    /// Called after <see cref="Approximation"/> has been advanced to load positions for matching.
    /// </summary>
    public abstract void ResetPositions();
    /// <summary>
    /// Find the next match on the current document, returning <c>false</c> if there are none.
    /// </summary>
    public abstract bool NextMatch();
    /// <summary>
    /// <para>
    /// The slop-adjusted weight of the current match
    /// </para>
    /// <para>
    /// The sum of the slop-adjusted weights is used as the freq for scoring
    /// </para>
    /// </summary>
    internal abstract float SloppyWeight();
    /// <summary>
    /// The start position of the current match
    /// </summary>
    internal abstract int StartPosition();
    /// <summary>
    /// The end position of the current match
    /// </summary>
    internal abstract int EndPosition();
    /// <summary>
    /// The start offset of the current match
    /// </summary>
    internal abstract int StartOffset();
    /// <summary>
    /// The end offset of the current match
    /// </summary>
    internal abstract int EndOffset();
    /// <summary>
    /// An estimate of the average cost of finding all matches on a document
    /// </summary>
    /// <seealso cref="TwoPhaseIterator.MatchCost()"/>
    public virtual float GetMatchCost()
    {
        return matchCost;
    }
}
