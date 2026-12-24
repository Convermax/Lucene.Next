using J2N;
using Lucene.Document;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;

namespace Lucene.Index;

[SuppressCodecs("SimpleText", "Direct")]
[TimeoutSuite(millis: 8 * TimeUnits.HOUR)]
[Monster("takes ~ 2 hours if the heap is 5gb")]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed")]
public class Test2BNumericDocValues : LuceneTestCase
{
    // indexes IndexWriter.MAX_DOCS docs with an increasing dv field
    public virtual void TestNumerics()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BNumerics"));
        if (dir is MockDirectoryWrapper)
        {
            ((MockDirectoryWrapper)(dir)).SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        }

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetRAMBufferSizeMB(256.0).SetMergeScheduler(new ConcurrentMergeScheduler()).SetMergePolicy(NewLogMergePolicy(10)).SetOpenMode(IndexWriterConfig.OpenMode.CREATE).SetCodec(TestUtil.GetDefaultCodec(false)));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        NumericDocValuesField dvField = new NumericDocValuesField("dv", 0);
        doc.Add(dvField);
        for (int i = 0; i < IndexWriter.MAX_DOCS; i++)
        {
            dvField.SetLongValue(i);
            w.AddDocument(doc);
            if (i % 100000 == 0)
            {
                DummySystem.@out.Println("indexed: " + i);
                DummySystem.@out.Flush();
            }
        }

        w.ForceMerge(1);
        w.Dispose();
        DummySystem.@out.Println("verifying...");
        DummySystem.@out.Flush();
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(dir);
        long expectedValue = 0;
        foreach (LeafReaderContext context in r.Leaves())
        {
            LeafReader reader = context.Reader();
            NumericDocValues dv = reader.GetNumericDocValues("dv");
            for (int i = 0; i < reader.MaxDoc(); i++)
            {
                AssertEquals(i, dv.NextDoc());
                AssertEquals(expectedValue, dv.LongValue());
                expectedValue++;
            }
        }

        r.Dispose();
        dir.Dispose();
    }
}
