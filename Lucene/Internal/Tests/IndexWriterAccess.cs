using Lucene.Index;

namespace Lucene.Internal.Tests;

public interface IndexWriterAccess
{
    string SegString(Lucene.Index.IndexWriter iw);
    int GetSegmentCount(Lucene.Index.IndexWriter iw);
    bool IsClosed(Lucene.Index.IndexWriter iw);
    Lucene.Index.DirectoryReader GetReader(Lucene.Index.IndexWriter iw, bool applyDeletions, bool writeAllDeletes);
    int GetDocWriterThreadPoolSize(Lucene.Index.IndexWriter iw);
    bool IsDeleterClosed(Lucene.Index.IndexWriter iw);
    SegmentCommitInfo NewestSegment(Lucene.Index.IndexWriter iw);
}
