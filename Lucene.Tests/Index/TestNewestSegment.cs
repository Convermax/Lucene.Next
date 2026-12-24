using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestNewestSegment : LuceneTestCase
{
    public virtual void DoTestNewestSegment()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AssertNull(writer.NewestSegment());
        writer.Dispose();
        directory.Dispose();
    }
}
