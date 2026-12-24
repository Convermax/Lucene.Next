using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Index;

public class TestIndexWriterLockRelease : LuceneTestCase
{
    public virtual void DoTestIndexWriterLockRelease()
    {
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("testLockRelease"));
        try
        {
            new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        }
        catch (FileNotFoundException _)
        {
            try
            {
                new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
            }
            catch (FileNotFoundException __)
            {
            }
        }
        finally
        {
            dir.Dispose();
        }
    }
}
