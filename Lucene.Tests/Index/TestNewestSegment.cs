using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestNewestSegment : LuceneTestCase
{
    public virtual void DoTestNewestSegment()
    {
        Directory directory = NewDirectory();
        IndexWriter writer = new IndexWriter(directory, NewIndexWriterConfig(new MockAnalyzer(Random())));
        AssertNull(writer.NewestSegment());
        writer.Dispose();
        directory.Dispose();
    }
}
