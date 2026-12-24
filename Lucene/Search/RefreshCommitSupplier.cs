using Lucene.Index;

namespace Lucene.Search;

public interface RefreshCommitSupplier
{
    /// <summary>
    /// Expert: Returns the index commit that searcher should refresh on. A null return value (default)
    /// indicates reader should refresh on the latest commit.
    /// </summary>
    /// <param name = "reader">DirectoryReader to refresh</param>
    IndexCommit GetSearcherRefreshCommit(Lucene.Index.DirectoryReader reader)
    {
        return null;
    }
}
