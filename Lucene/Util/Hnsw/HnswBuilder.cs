using Lucene.Internal.Hppc;

namespace Lucene.Util.Hnsw;

/// <summary>
/// Interface for builder building the <see cref="OnHeapHnswGraph"/>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IHnswBuilder
{
    /// <summary>
    /// Adds all nodes to the graph up to the provided <c>maxOrd</c>.
    /// </summary>
    /// <param name="maxOrd">The maximum ordinal (excluded) of the nodes to be added.</param>
    OnHeapHnswGraph Build(int maxOrd);
    /// <summary>
    /// Inserts a doc with a vector value to the graph
    /// </summary>
    void AddGraphNode(int node);
    /// <summary>
    /// Inserts a doc with a vector value to the graph, searching on level 0 with provided entry points
    /// </summary>
    void AddGraphNode(int node, IntHashSet eps);
    /// <summary>
    /// Set info-stream to output debugging information
    /// </summary>
    void SetInfoStream(InfoStream infoStream);

    /// <summary>
    /// <para>
    /// Sets a check that is invoked before every node insertion during graph construction. The check
    /// may throw an exception to abort the build promptly, e.g. <c>Lucene.Index.MergePolicy.MergeAbortedException</c> when the merge that triggered the
    /// build has been aborted.
    /// </para>
    /// <para>
    /// The check must be non-null and can be set at most once.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">if the check was already set</exception>
    void SetAbortCheck(IORunnable abortCheck);

    OnHeapHnswGraph Graph { get; }
    /// <summary>
    /// Once this method is called, no further updates to the graph are accepted (addGraphNode will
    /// throw IllegalStateException). Final modifications to the graph (eg patching up disconnected
    /// components, re-ordering node ids for better delta compression) may be triggered, so callers
    /// should expect this call to take some time.
    /// </summary>
    OnHeapHnswGraph GetCompletedGraph();
}
