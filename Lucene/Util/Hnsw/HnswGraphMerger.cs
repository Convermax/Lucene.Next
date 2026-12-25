using Lucene.Codecs;
using Lucene.Index;

namespace Lucene.Util.Hnsw;

/// <summary>
/// Abstraction of merging multiple graphs into one on-heap graph
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IHnswGraphMerger
{
    /// <summary>
    /// Adds a reader to the graph merger to record the state
    /// </summary>
    /// <param name = "reader">KnnVectorsReader to add to the merger</param>
    /// <param name = "docMap">MergeState.DocMap for the reader</param>
    /// <param name = "liveDocs">Bits representing live docs, can be null</param>
    /// <returns>this</returns>
    /// <exception cref = "IOException">If an error occurs while reading from the merge state</exception>
    IHnswGraphMerger AddReader(KnnVectorsReader reader, MergeState.DocMap docMap, IBits liveDocs);
    /// <summary>
    /// Merge and produce the on heap graph
    /// </summary>
    /// <param name = "mergedVectorValues">view of the vectors in the merged segment</param>
    /// <param name = "infoStream">optional info stream to set to builder</param>
    /// <param name = "maxOrd">max number of vectors that will be added to the graph</param>
    /// <returns>merged graph</returns>
    /// <exception cref = "IOException">during merge</exception>
    OnHeapHnswGraph Merge(KnnVectorValues mergedVectorValues, InfoStream infoStream, int maxOrd);
}
