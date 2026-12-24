using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Index;

public class TestIndexWriterLockRelease : LuceneTestCase
{
    public virtual void DoTestIndexWriterLockRelease()
    {
        Directory dir = NewFSDirectory(CreateTempDir("testLockRelease"));
        try
        {
            new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        }
        catch (FileNotFoundException)
        {
            try
            {
                new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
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
