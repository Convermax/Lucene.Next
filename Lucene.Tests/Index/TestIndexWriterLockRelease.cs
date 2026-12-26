using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestIndexWriterLockRelease : LuceneTestCase
{
    public virtual void DoTestIndexWriterLockRelease()
    {
        Directory dir = NewFSDirectory(CreateTempDir("testLockRelease"));
        try
        {
            new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { OpenMode = OpenMode.Append });
        }
        catch (FileNotFoundException)
        {
            try
            {
                new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { OpenMode = OpenMode.Append });
            }
            catch (FileNotFoundException)
            {
            }
        }
        finally
        {
            dir.Dispose();
        }
    }
}
