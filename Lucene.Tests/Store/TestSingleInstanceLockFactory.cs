using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Store;

public class TestSingleInstanceLockFactory : BaseLockFactoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        return NewDirectory(Random(), new SingleInstanceLockFactory());
    }

    // Verify: basic locking on single instance lock factory (can't create two IndexWriters)
    public virtual void TestDefaultLockFactory()
    {
        ByteBuffersDirectory dir = new ByteBuffersDirectory();
        AssertTrue(dir.lockFactory is SingleInstanceLockFactory);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        // Create a 2nd IndexWriter.  This should fail.
        ExpectThrows<System.IO.IOException>(typeof(System.IO.IOException), (() =>
        {
            new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        }));
        writer.Dispose();
    }
}
