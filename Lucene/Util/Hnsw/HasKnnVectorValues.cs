using Lucene.Index;

namespace Lucene.Util.Hnsw;

/// <summary>
/// Implementors can return the KnnVectorValues from which their scorers read.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IHasKnnVectorValues
{
    /// <summary>
    /// Returns the backing vector values, or null.
    /// </summary>
    KnnVectorValues Values { get; }
}
