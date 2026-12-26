using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

[SuppressCodecs("SimpleText", "Direct")]
[TimeoutSuite(millis: 80 * TimeUnits.Hour)]
[Monster("Takes ~30min")]
[SuppressSysoutChecks(bugUrl: "Stuff gets printed")]
public class Test2BDocs : LuceneTestCase
{
    // indexes int.MaxValue docs with indexed field(s)
    public virtual void DoTest2BDocs()
    {
        BaseDirectoryWrapper dir = NewFSDirectory(CreateTempDir("2BDocs"));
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
        Field field = new Field("f1", "a", StringField.TypeNotStored);
        doc.Add(field);
        for (int i = 0; i < IndexWriter.MaxDocs; i++)
        {
            w.AddDocument(doc);
            if (i % (10 * 1000 * 1000) == 0)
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
        BytesRef term = new BytesRef(1);
        term.Bytes[0] = (byte)'a';
        term.Length = 1;
        long skips = 0;
        Random rnd = Random();
        long start = JavaSystem.NanoTime();
        foreach (LeafReaderContext context in r.Leaves)
        {
            LeafReader reader = context.Reader;
            int lim = context.Reader.MaxDoc;
            Terms terms = reader.GetTerms("f1");
            for (int i = 0; i < 10000; i++)
            {
                TermsEnum te = terms.GetIterator();
                AssertTrue(te.SeekExact(term));
                PostingsEnum docs = te.GetPostings(null);
                // skip randomly through the term
                for (int target = -1; ;)
                {
                    int maxSkipSize = lim - target + 1;
                    // do a smaller skip half of the time
                    if (rnd.NextBoolean())
                    {
                        maxSkipSize = Math.Min(256, maxSkipSize);
                    }

                    int newTarget = target + rnd.NextInt(maxSkipSize) + 1;
                    if (newTarget >= lim)
                    {
                        // we already skipped to end, so break.
                        if (target + 1 >= lim)
                            break;
                        // skip to end
                        newTarget = lim - 1;
                    }

                    target = newTarget;
                    int res = docs.Advance(target);
                    if (res == PostingsEnum.NoMoreDocs)
                        break;
                    AssertTrue(res >= target);
                    skips++;
                    target = res;
                }
            }
        }

        r.Dispose();
        dir.Dispose();
        long end = JavaSystem.NanoTime();
        JavaSystem.Out.Println("Skip count=" + skips + " seconds=" + TimeUnit.Nanoseconds.ToSeconds(end - start));
        if (Asserts.Enabled && !(skips > 0))
            throw new InvalidOperationException("skips>0");
    }
}
