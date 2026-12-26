namespace Lucene.Search.MatchHighlight;

/// <summary>
/// Determines how match offset regions are computed from <see cref="IMatchesIterator"/>. Several
/// possibilities exist, ranging from retrieving offsets directly from a match instance to
/// re-evaluating the document's field and recomputing offsets from there.
/// </summary>
public interface IOffsetsRetrievalStrategy
{
    /// <summary>
    /// Return value offsets (match ranges) acquired from the given <see cref="IMatchesIterator"/>.
    /// </summary>
    IList<OffsetRange> Get(IMatchesIterator matchesIterator, MatchRegionRetriever.IFieldValueProvider doc);
}
