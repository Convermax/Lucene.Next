using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Store;

public class TestSingleInstanceLockFactory : BaseLockFactoryTestCase
{
    protected override Directory GetDirectory(FileSystemInfo path)
    {
        return NewDirectory(Random(), new SingleInstanceLockFactory());
    }

    // Verify: basic locking on single instance lock factory (can't create two IndexWriters)
    public virtual void TestDefaultLockFactory()
    {
        ByteBuffersDirectory dir = new ByteBuffersDirectory();
        AssertTrue(dir.lockFactory is SingleInstanceLockFactory);
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        // Create a 2nd IndexWriter.  This should fail.
        ExpectThrows<IOException>(typeof(IOException), (() =>
        {
            new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.APPEND));
        }));
        writer.Dispose();
    }
}
