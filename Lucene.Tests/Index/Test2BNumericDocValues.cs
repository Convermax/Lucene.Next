using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Index;

[SuppressCodecs("SimpleText", "Direct")]
[TimeoutSuite(millis: 8 * TimeUnits.Hour)]
[Monster("takes ~ 2 hours if the heap is 5gb")]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed")]
public class Test2BNumericDocValues : LuceneTestCase
{
    // indexes IndexWriter.MaxDocs docs with an increasing dv field
    public virtual void TestNumerics()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BNumerics"));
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
            Codec = TestUtil.GetDefaultCodec(false)
        });
        Document doc = new Document();
        NumericDocValuesField dvField = new NumericDocValuesField("dv", 0);
        doc.Add(dvField);
        for (int i = 0; i < IndexWriter.MaxDocs; i++)
        {
            dvField.SetLongValue(i);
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
        long expectedValue = 0;
        foreach (LeafReaderContext context in r.Leaves)
        {
            LeafReader reader = context.Reader;
            NumericDocValues dv = reader.GetNumericDocValues("dv");
            for (int i = 0; i < reader.MaxDoc; i++)
            {
                AssertEquals(i, dv.NextDoc());
                AssertEquals(expectedValue, dv.LongValue);
                expectedValue++;
            }
        }

        r.Dispose();
        dir.Dispose();
    }
}
