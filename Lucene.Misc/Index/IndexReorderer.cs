using Lucene.Index;

namespace Lucene.Misc.Index;

/// <summary>
/// Interface for docid-reordering expected by <see cref="BPReorderingMergePolicy"/>.
/// </summary>
public interface IIndexReorderer
{
    /// <summary>
    /// Returns a mapping from old to new docids.
    /// </summary>
    /// <param name="reader">the reader whose docs are to be reordered</param>
    /// <param name="tempDir">temporary files may be stored here while reordering.</param>
    /// <param name="scheduler">may be used to parallelize reordering work.</param>
    Sorter.DocMap ComputeDocMap(CodecReader reader, Directory tempDir, TaskScheduler scheduler);
}
