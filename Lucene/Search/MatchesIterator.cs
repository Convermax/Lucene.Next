namespace Lucene.Search;

/// <summary>
/// <para>
/// An iterator over match positions (and optionally offsets) for a single document and field
/// </para>
/// <para>
/// To iterate over the matches, call <c>Next()</c> until it returns <c>false</c>, retrieving
/// positions and/or offsets after each call. You should not call the position or offset methods
/// before <c>Next()</c> has been called, or after <c>Next()</c> has returned <c>false</c>.
/// </para>
/// <para>
/// Matches from some queries may span multiple positions. You can retrieve the positions of
/// individual matching terms on the current match by calling <c>GetSubMatches()</c>.
/// </para>
/// <para>
/// Matches are ordered by start position, and then by end position. Match intervals may overlap.
/// </para>
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>See <c>Weight.Matches(LeafReaderContext, int)</c></para>
/// </remarks>
public interface IMatchesIterator
{
    /// <summary>
    /// Advance the iterator to the next match position
    /// </summary>
    /// <returns><c>true</c> if matches have not been exhausted</returns>
    bool Next();
    /// <summary>
    /// <para>
    /// The start position of the current match, or <c>-1</c> if positions are not available
    /// </para>
    /// <para>
    /// Should only be called after <c>Next()</c> has returned <c>true</c>
    /// </para>
    /// </summary>
    int StartPosition { get; }
    /// <summary>
    /// <para>
    /// The end position of the current match, or <c>-1</c> if positions are not available
    /// </para>
    /// <para>
    /// Should only be called after <c>Next()</c> has returned <c>true</c>
    /// </para>
    /// </summary>
    int EndPosition { get; }
    /// <summary>
    /// <para>
    /// The starting offset of the current match, or <c>-1</c> if offsets are not available
    /// </para>
    /// <para>
    /// Should only be called after <c>Next()</c> has returned <c>true</c>
    /// </para>
    /// </summary>
    int StartOffset { get; }
    /// <summary>
    /// <para>
    /// The ending offset of the current match, or <c>-1</c> if offsets are not available
    /// </para>
    /// <para>
    /// Should only be called after <c>Next()</c> has returned <c>true</c>
    /// </para>
    /// </summary>
    int EndOffset { get; }
    /// <summary>
    /// <para>
    /// Returns a MatchesIterator that iterates over the positions and offsets of individual terms
    /// within the current match
    /// </para>
    /// <para>
    /// Returns <c>null</c> if there are no submatches (ie the current iterator is at the leaf
    /// level)
    /// </para>
    /// <para>
    /// Should only be called after <c>Next()</c> has returned <c>true</c>
    /// </para>
    /// </summary>
    IMatchesIterator GetSubMatches();
    /// <summary>
    /// <para>
    /// Returns the Query causing the current match
    /// </para>
    /// <para>
    /// If this <see cref="IMatchesIterator"/> has been returned from a <c>GetSubMatches()</c> call, then
    /// returns a <see cref="TermQuery"/> equivalent to the current match
    /// </para>
    /// <para>
    /// Should only be called after <c>Next()</c> has returned <c>true</c>
    /// </para>
    /// </summary>
    Query Query { get; }
}
