using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

[SuppressCodecs("SimpleText", "Direct", "Compressing")]
[TimeoutSuite(millis: int.MaxValue)]
[Monster("takes at least 4 hours and consumes many GB of temp disk space")]
public class Test2BPoints : LuceneTestCase
{
    public virtual void Test1D()
    {
        Directory dir = FSDirectory.Open(CreateTempDir("2BPoints1D"));
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            Codec = GetCodec(),
            MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush,
            RAMBufferSizeMB = 256.0,
            MergeScheduler = new ConcurrentMergeScheduler(),
            MergePolicy = NewLogMergePolicy(10),
            OpenMode = OpenMode.Create
        };
        iwc.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        ((ConcurrentMergeScheduler)iwc.MergeScheduler).SetMaxMergesAndThreads(6, 3);
        IndexWriter w = new IndexWriter(dir, iwc);
        MergePolicy mp = w.Config.MergePolicy;
        if (mp is LogByteSizeMergePolicy)
        {
            // 1 petabyte:
            ((LogByteSizeMergePolicy)mp).MaxMergeMB = 1024 * 1024 * 1024;
        }

        int numDocs = (int.MaxValue / 26) + 1;
        int counter = 0;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            for (int j = 0; j < 26; j++)
            {
                long x = ((long)Random().NextInt() << 32) | (long)counter;
                doc.Add(new LongPoint("long", x));
                counter++;
            }

            w.AddDocument(doc);
            if (Verbose && i % 100000 == 0)
            {
                JavaSystem.Out.Println(i + " of " + numDocs + "...");
            }
        }

        w.ForceMerge(1);
        DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(numDocs, s.Count(LongPoint.NewRangeQuery("long", long.MinValue, long.MaxValue)));
        AssertTrue(r.Leaves[0].Reader.GetPointValues("long").Count > int.MaxValue);
        r.Dispose();
        w.Dispose();
        JavaSystem.Out.Println("TEST: now CheckIndex");
        TestUtil.CheckIndex(dir);
        dir.Dispose();
    }

    public virtual void Test2D()
    {
        Directory dir = FSDirectory.Open(CreateTempDir("2BPoints2D"));
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            Codec = GetCodec(),
            MaxBufferedDocs = IndexWriterConfig.DisableAutoFlush,
            RAMBufferSizeMB = 256.0,
            MergeScheduler = new ConcurrentMergeScheduler(),
            MergePolicy = NewLogMergePolicy(10),
            OpenMode = OpenMode.Create
        };
        iwc.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        ((ConcurrentMergeScheduler)iwc.MergeScheduler).SetMaxMergesAndThreads(6, 3);
        IndexWriter w = new IndexWriter(dir, iwc);
        MergePolicy mp = w.Config.MergePolicy;
        if (mp is LogByteSizeMergePolicy)
        {
            // 1 petabyte:
            ((LogByteSizeMergePolicy)mp).MaxMergeMB = 1024 * 1024 * 1024;
        }

        int numDocs = (int.MaxValue / 26) + 1;
        int counter = 0;
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            for (int j = 0; j < 26; j++)
            {
                long x = ((long)Random().NextInt() << 32) | (long)counter;
                long y = ((long)Random().NextInt() << 32) | (long)Random().NextInt();
                doc.Add(new LongPoint("long", x, y));
                counter++;
            }

            w.AddDocument(doc);
            if (Verbose && i % 100000 == 0)
            {
                JavaSystem.Out.Println(i + " of " + numDocs + "...");
            }
        }

        w.ForceMerge(1);
        DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(numDocs, s.Count(LongPoint.NewRangeQuery("long", new long[] { long.MinValue, long.MinValue }, new long[] { long.MaxValue, long.MaxValue })));
        AssertTrue(r.Leaves[0].Reader.GetPointValues("long").Count > int.MaxValue);
        r.Dispose();
        w.Dispose();
        JavaSystem.Out.Println("TEST: now CheckIndex");
        TestUtil.CheckIndex(dir);
        dir.Dispose();
    }

    private static Codec GetCodec()
    {
        return Codec.Default;
    }
}
