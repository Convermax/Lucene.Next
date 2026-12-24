namespace Lucene.Search;

public interface Matches : IEnumerable<string>
{
    /// <summary>
    /// Returns a {@link MatchesIterator} over the matches for a single field, or {@code null} if there
    /// are no matches in that field.
    /// </summary>
    MatchesIterator GetMatches(string field);
    /// <summary>
    /// Returns a collection of Matches that make up this instance; if it is not a composite, then this
    /// returns an empty list
    /// </summary>
    ICollection<Matches> GetSubMatches();
}
