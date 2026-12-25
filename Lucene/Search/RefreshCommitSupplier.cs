using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// Expert: Interface to supply commit for searcher refresh.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface IRefreshCommitSupplier
{
    /// <summary>
    /// Expert: Returns the index commit that searcher should refresh on. A null return value (default)
    /// indicates reader should refresh on the latest commit.
    /// </summary>
    /// <param name = "reader">DirectoryReader to refresh</param>
    IndexCommit GetSearcherRefreshCommit(DirectoryReader reader)
    {
        return null;
    }
}
