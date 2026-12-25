using Lucene.Util.Hnsw;

namespace Lucene.Codecs.Hnsw;

/// <summary>
/// An interface that provides an HNSW graph. This interface is useful when gathering multiple HNSW
/// graphs to bootstrap segment merging. The graph may be off the JVM heap.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IHnswGraphProvider
{
    /// <summary>
    /// <para>
    /// Return the stored HnswGraph for the given field.
    /// </para>
    /// <para>
    /// Each call returns a new instance. An instance is not thread-safe, but separate instances can
    /// be read concurrently, so callers that read the graph from several threads get one per thread.
    /// </para>
    /// </summary>
    /// <param name="field">the field containing the graph</param>
    /// <returns>the HnswGraph for the given field if found</returns>
    /// <exception cref="IOException">when reading potentially off-heap graph fails</exception>
    HnswGraph GetGraph(string field);
}
