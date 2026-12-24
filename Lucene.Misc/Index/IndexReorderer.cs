using J2N;
using Lucene.Index;

namespace Lucene.Misc.Index;

public interface IndexReorderer
{
    /// <summary>
    /// Returns a mapping from old to new docids.
    /// </summary>
    /// <param name = "reader">the reader whose docs are to be reordered</param>
    /// <param name = "tempDir">temporary files may be stored here while reordering.</param>
    /// <param name = "executor">may be used to parallelize reordering work.</param>
    Lucene.Index.Sorter.DocMap ComputeDocMap(CodecReader reader, Lucene.Store.Directory tempDir, Executor executor);
}
