using Lucene.Index;

namespace Lucene.Internal.Tests;

/// <summary>
/// Access to <c>Lucene.Index.IndexWriter</c> internals exposed to the test framework.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IIndexWriterAccess
{
    string SegString(IndexWriter iw);
    int GetSegmentCount(IndexWriter iw);
    bool IsClosed(IndexWriter iw);
    DirectoryReader GetReader(IndexWriter iw, bool applyDeletions, bool writeAllDeletes);
    int GetDocWriterThreadPoolSize(IndexWriter iw);
    bool IsDeleterClosed(IndexWriter iw);
    SegmentCommitInfo NewestSegment(IndexWriter iw);
}
