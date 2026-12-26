using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Store;

public abstract class TestByteBuffersDirectoryBase : BaseDirectoryTestCase
{
    private Func<ByteBuffersDirectory> implSupplier;
    public TestByteBuffersDirectoryBase(Func<ByteBuffersDirectory> implSupplier, string name)
    {
        this.implSupplier = implSupplier;
    }

    protected override Directory GetDirectory(FileSystemInfo path)
    {
        return implSupplier.Get();
    }

    public virtual void TestBuildIndex()
    {
        using (Directory dir = GetDirectory(null))
        using (IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { OpenMode = OpenMode.Create }))
        {
            int docs = RandomizedTest.RandomIntBetween(0, 10);
            for (int i = docs; i > 0; i--)
            {
                Document doc = new Document();
                doc.Add(NewStringField("content", English.IntToEnglish(i).Trim(), Field.Store.Yes));
                writer.AddDocument(doc);
            }

            writer.Commit();
            AssertEquals(docs, writer.GetDocStats().NumDocs);
        }
    }
}

public class TestByteBuffersDirectoryByteArray : TestByteBuffersDirectoryBase
{
    public TestByteBuffersDirectoryByteArray() : base((Func<ByteBuffersDirectory>)(() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), () => new ByteBuffersDataOutput(), ByteBuffersDirectory.OutputAsByteArray)), "byte array (heap)")
    {
    }
}

public class TestByteBuffersDirectoryOneBuffer : TestByteBuffersDirectoryBase
{
    public TestByteBuffersDirectoryOneBuffer() : base((Func<ByteBuffersDirectory>)(() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), () => new ByteBuffersDataOutput(), ByteBuffersDirectory.OutputAsOneBuffer)), "one buffer (heap)")
    {
    }
}

public class TestByteBuffersDirectoryManyBuffers : TestByteBuffersDirectoryBase
{
    public TestByteBuffersDirectoryManyBuffers() : base((Func<ByteBuffersDirectory>)(() => new ByteBuffersDirectory(new SingleInstanceLockFactory(), () => new ByteBuffersDataOutput(), ByteBuffersDirectory.OutputAsManyBuffers)), "many buffers (heap)")
    {
    }
}
