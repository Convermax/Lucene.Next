using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

public interface HnswGraphProvider
{
    /// <summary>
    /// Return the stored HnswGraph for the given field.
    ///
    /// <p>Each call returns a new instance. An instance is not thread-safe, but separate instances can
    /// be read concurrently, so callers that read the graph from several threads get one per thread.
    /// </summary>
    /// <param name = "field">the field containing the graph</param>
    /// <returns>the HnswGraph for the given field if found</returns>
    /// <exception cref = "IOException">when reading potentially off-heap graph fails</exception>
    HnswGraph GetGraph(string field);
}
