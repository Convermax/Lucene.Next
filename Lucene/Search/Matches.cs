namespace Lucene.Search;

/// <summary>
/// <para>
/// Reports the positions and optionally offsets of all matching terms in a query for a single
/// document
/// </para>
/// <para>
/// To obtain a <see cref="MatchesIterator"/> for a particular field, call <c>GetMatches(string)</c>.
/// Note that you can call <c>GetMatches(string)</c> multiple times to retrieve new iterators, but
/// it is not thread-safe.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface Matches : IEnumerable<string>
{
    /// <summary>
    /// Returns a <see cref="MatchesIterator"/> over the matches for a single field, or <c>null</c> if there
    /// are no matches in that field.
    /// </summary>
    MatchesIterator GetMatches(string field);
    /// <summary>
    /// Returns a collection of Matches that make up this instance; if it is not a composite, then this
    /// returns an empty list
    /// </summary>
    ICollection<Matches> GetSubMatches();
}
