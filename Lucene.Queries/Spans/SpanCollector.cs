using Lucene.Index;

namespace Lucene.Queries.Spans;

/// <summary>
/// An interface defining the collection of postings information from the leaves of a <see cref="Spans"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface ISpanCollector
{
    /// <summary>
    /// Collect information from postings
    /// </summary>
    /// <param name="postings">a <see cref="PostingsEnum"/></param>
    /// <param name="position">the position of the PostingsEnum</param>
    /// <param name="term">the <see cref="Term"/> for this postings list</param>
    /// <exception cref="IOException">on error</exception>
    void CollectLeaf(PostingsEnum postings, int position, Term term);
    /// <summary>
    /// Call to indicate that the driving Spans has moved to a new position
    /// </summary>
    void Reset();
}
