using J2N;
using Lucene.Document;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Index.IndexWriterConfig;

namespace Lucene.Store;

public abstract class TestByteBuffersDirectoryBase : BaseDirectoryTestCase
{
    private Func<ByteBuffersDirectory> implSupplier;
    public TestByteBuffersDirectoryBase(Func<ByteBuffersDirectory> implSupplier, string name)
    {
        this.implSupplier = implSupplier;
    }

    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path)
    {
        return implSupplier.Get();
    }

    public virtual void TestBuildIndex()
    {
        using (Lucene.Store.Directory dir = GetDirectory(null))
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE)))
        {
            int docs = RandomizedTest.RandomIntBetween(0, 10);
            for (int i = docs; i > 0; i--)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewStringField("content", English.IntToEnglish(i).Trim(), Field.Store.YES));
                writer.AddDocument(doc);
            }

            writer.Commit();
            AssertEquals(docs, writer.GetDocStats().numDocs);
        }
    }
}

public class TestByteBuffersDirectoryByteArray : TestByteBuffersDirectoryBase
{
    public TestByteBuffersDirectoryByteArray() : base((Func<ByteBuffersDirectory>)((() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), () => new ByteBuffersDataOutput(), ByteBuffersDirectory.OUTPUT_AS_BYTE_ARRAY))), "byte array (heap)")
    {
    }
}

public class TestByteBuffersDirectoryOneBuffer : TestByteBuffersDirectoryBase
{
    public TestByteBuffersDirectoryOneBuffer() : base((Func<ByteBuffersDirectory>)((() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), () => new ByteBuffersDataOutput(), ByteBuffersDirectory.OUTPUT_AS_ONE_BUFFER))), "one buffer (heap)")
    {
    }
}

public class TestByteBuffersDirectoryManyBuffers : TestByteBuffersDirectoryBase
{
    public TestByteBuffersDirectoryManyBuffers() : base((Func<ByteBuffersDirectory>)((() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), () => new ByteBuffersDataOutput(), ByteBuffersDirectory.OUTPUT_AS_MANY_BUFFERS))), "many buffers (heap)")
    {
    }
}
