using Lucene.Index;

namespace Lucene.Internal.Tests;

public interface IndexWriterAccess
{
    string SegString(IndexWriter iw);
    int GetSegmentCount(IndexWriter iw);
    bool IsClosed(IndexWriter iw);
    DirectoryReader GetReader(IndexWriter iw, bool applyDeletions, bool writeAllDeletes);
    int GetDocWriterThreadPoolSize(IndexWriter iw);
    bool IsDeleterClosed(IndexWriter iw);
    SegmentCommitInfo NewestSegment(IndexWriter iw);
}
