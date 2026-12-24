using Lucene.Index;

namespace Lucene.Queries.Spans;

public interface SpanCollector
{
    /// <summary>
    /// Collect information from postings
    /// </summary>
    /// <param name = "postings">a {@link PostingsEnum}</param>
    /// <param name = "position">the position of the PostingsEnum</param>
    /// <param name = "term">the {@link Term} for this postings list</param>
    /// <exception cref = "IOException">on error</exception>
    void CollectLeaf(PostingsEnum postings, int position, Term term);
    /// <summary>
    /// Call to indicate that the driving Spans has moved to a new position
    /// </summary>
    void Reset();
}
