using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

[SuppressCodecs("SimpleText", "Direct")]
[TimeoutSuite(millis: 80 * TimeUnits.Hour)]
[Monster("Takes ~ 6 hours if the heap is 5gb")]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed")]
public class Test2BSortedDocValuesOrds : LuceneTestCase
{
    // indexes int.MaxValue docs with a fixed binary field
    public virtual void Test2BOrds()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BOrds"));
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
        SortedDocValuesField dvField = new SortedDocValuesField("dv", data);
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
        int counter = 0;
        foreach (LeafReaderContext context in r.Leaves)
        {
            LeafReader reader = context.Reader;
            SortedDocValues dv = DocValues.GetSorted(reader, "dv");
            for (int i = 0; i < reader.MaxDoc; i++)
            {
                AssertEquals(i, dv.NextDoc());
                bytes[0] = (byte)(counter >> 24);
                bytes[1] = (byte)(counter >> 16);
                bytes[2] = (byte)(counter >> 8);
                bytes[3] = (byte)counter;
                counter++;
                BytesRef term = dv.LookupOrd(dv.OrdValue);
                AssertEquals(data, term);
            }
        }

        r.Dispose();
        dir.Dispose();
    } // TODO: variable
}
