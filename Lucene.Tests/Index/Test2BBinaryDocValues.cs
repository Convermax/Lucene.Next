using Lucene.Documents;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

[SuppressCodecs("SimpleText", "Direct")]
[TimeoutSuite(millis: 80 * TimeUnits.Hour)]
[Monster("takes ~ 6 hours if the heap is 5gb")]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed.")]
public class Test2BBinaryDocValues : LuceneTestCase
{
    // indexes IndexWriter.MaxDocs docs with a fixed binary field
    public virtual void TestFixedBinary()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BFixedBinary"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)dir).SetThrottling(MockDirectoryWrapper.Throttling.Never);
        }

        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush,
            RAMBufferSizeMB = 256.0,
            MergeScheduler = new ConcurrentMergeScheduler(),
            MergePolicy = NewLogMergePolicy(10),
            OpenMode = OpenMode.Create,
            Codec = TestUtil.GetDefaultCodec()
        });
        w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        Document doc = new Document();
        byte[] bytes = new byte[4];
        BytesRef data = new BytesRef(bytes);
        BinaryDocValuesField dvField = new BinaryDocValuesField("dv", data);
        doc.Add(dvField);
        for (int i = 0; i < IndexWriter.MaxDocs; i++)
        {
            bytes[0] = (byte)(i >> 24);
            bytes[1] = (byte)(i >> 16);
            bytes[2] = (byte)(i >> 8);
            bytes[3] = (byte)i;
            w.AddDocument(doc);
            if (i % 100000 == 0)
            {
                JavaSystem.Out.Println("indexed: " + i);
                JavaSystem.Out.Flush();
            }
        }

        w.ForceMerge(1);
        w.Dispose();
        JavaSystem.Out.Println("verifying...");
        JavaSystem.Out.Flush();
        DirectoryReader r = DirectoryReader.Open(dir);
        int expectedValue = 0;
        foreach (LeafReaderContext context in r.Leaves)
        {
            LeafReader reader = context.Reader;
            BinaryDocValues dv = reader.GetBinaryDocValues("dv");
            for (int i = 0; i < reader.MaxDoc; i++)
            {
                bytes[0] = (byte)(expectedValue >> 24);
                bytes[1] = (byte)(expectedValue >> 16);
                bytes[2] = (byte)(expectedValue >> 8);
                bytes[3] = (byte)expectedValue;
                AssertEquals(i, dv.NextDoc());
                BytesRef term = dv.BinaryValue;
                AssertEquals(data, term);
                expectedValue++;
            }
        }

        r.Dispose();
        dir.Dispose();
    }

    // indexes IndexWriter.MaxDocs docs with a variable binary field
    public virtual void TestVariableBinary()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BVariableBinary"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)dir).SetThrottling(MockDirectoryWrapper.Throttling.Never);
        }

        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush,
            RAMBufferSizeMB = 256.0,
            MergeScheduler = new ConcurrentMergeScheduler(),
            MergePolicy = NewLogMergePolicy(10),
            OpenMode = OpenMode.Create,
            Codec = TestUtil.GetDefaultCodec()
        });
        w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        Document doc = new Document();
        byte[] bytes = new byte[4];
        ByteArrayDataOutput encoder = new ByteArrayDataOutput(bytes);
        BytesRef data = new BytesRef(bytes);
        BinaryDocValuesField dvField = new BinaryDocValuesField("dv", data);
        doc.Add(dvField);
        for (int i = 0; i < IndexWriter.MaxDocs; i++)
        {
            encoder.Reset(bytes);
            // 1, 2, or 3 bytes
            encoder.WriteVInt(i % 65535);
            data.Length = encoder.Position;
            w.AddDocument(doc);
            if (i % 100000 == 0)
            {
                JavaSystem.Out.Println("indexed: " + i);
                JavaSystem.Out.Flush();
            }
        }

        w.ForceMerge(1);
        w.Dispose();
        JavaSystem.Out.Println("verifying...");
        JavaSystem.Out.Flush();
        DirectoryReader r = DirectoryReader.Open(dir);
        int expectedValue = 0;
        ByteArrayDataInput input = new ByteArrayDataInput();
        foreach (LeafReaderContext context in r.Leaves)
        {
            LeafReader reader = context.Reader;
            BinaryDocValues dv = reader.GetBinaryDocValues("dv");
            for (int i = 0; i < reader.MaxDoc; i++)
            {
                AssertEquals(i, dv.NextDoc());
                BytesRef term = dv.BinaryValue;
                input.Reset(term.Bytes, term.Offset, term.Length);
                AssertEquals(expectedValue % 65535, input.ReadVInt());
                AssertTrue(input.Eof);
                expectedValue++;
            }
        }

        r.Dispose();
        dir.Dispose();
    }
}
