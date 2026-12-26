using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestMergeDocValuesCarryOverRace : LuceneTestCase
{
    public virtual void TestLatestUpdateSurvivesConcurrentMerge()
    {
        CountDownLatch mergeWarming = new CountDownLatch(1);
        CountDownLatch releaseMerge = new CountDownLatch(1);
        CountDownLatch packetApplied = new CountDownLatch(1);
        CountDownLatch releasePacket = new CountDownLatch(1);
        AtomicReference<ThreadWrapper> pauseThread = new AtomicReference<ThreadWrapper>();
        MergeScheduler.IMergeSource[] source = new MergeScheduler.IMergeSource[1];
        IndexWriterConfig iwc = new IndexWriterConfig()
        {
            Codec = TestUtil.GetDefaultCodec(),
            /* With overlays enabled, updates resolved during a merge are carried over from the */
            /* on-disk columns, the path this test exercises. */
            MaxDocValuesOverlays = 16,
            MergeScheduler = new AnonymousMergeScheduler(source),
            MergedSegmentWarmer = _ =>
        {
            mergeWarming.CountDown();
            Await(releaseMerge);
        },
            InfoStream = new AnonymousInfoStream(pauseThread, packetApplied, releasePacket)
        };
        using (Directory dir = new ByteBuffersDirectory())
        using (IndexWriter w = new IndexWriter(dir, iwc))
        {
            w.AddDocument(Doc("k0"));
            w.AddDocument(Doc("k1"));
            w.Flush();
            w.AddDocument(Doc("k1"));
            w.Flush();
            w.ForceMerge(1, false);
            MergePolicy.OneMerge merge = source[0].GetNextMerge();
            ThreadWrapper merger = new ThreadWrapper(() => Run(() => source[0].Merge(merge)));
            merger.Start();
            Await(mergeWarming);

            w.Config.RAMBufferSizeMB = 0.00001;
            w.UpdateNumericDocValue(new Term("key", "k0"), "n", 1);
            DirectoryReader.Open(w).Dispose();
            ThreadWrapper updater = new ThreadWrapper(() => Run(() => w.UpdateNumericDocValue(new Term("key", "k0"), "n", 2)));
            pauseThread.Set(updater);
            updater.Start();
            Await(packetApplied);
            w.UpdateNumericDocValue(new Term("key", "none"), "n", 7);
            w.UpdateNumericDocValue(new Term("key", "k1"), "n", 9);
            releaseMerge.CountDown();
            merger.Join();
            releasePacket.CountDown();
            updater.Join();
            w.Commit();

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                int doc = new IndexSearcher(r).Search(new TermQuery(new Term("key", "k0")), 1).ScoreDocs[0].Doc;
                NumericDocValues n = MultiDocValues.GetNumericValues(r, "n");
                AssertTrue(n.AdvanceExact(doc));
                // The last acknowledged update to k0 (n=2) must survive the merge.
                AssertEquals(2, n.LongValue);
            }
        }
    }

    private sealed class AnonymousMergeScheduler(MergeScheduler.IMergeSource[] source) : MergeScheduler
    {
        public override void Merge(IMergeSource mergeSource, MergeTrigger trigger)
        {
            source[0] = mergeSource;
        }

        public override void Dispose()
        {
        }
    }

    private sealed class AnonymousInfoStream(AtomicReference<ThreadWrapper> pauseThread, CountDownLatch packetApplied, CountDownLatch releasePacket) : InfoStream
    {
        public override void Message(string component, string message)
        {
            if (message.StartsWith("applyDocValuesUpdates") && pauseThread.CompareAndSet(Thread.CurrentThread, null))
            {
                packetApplied.CountDown();
                Await(releasePacket);
            }
        }

        public override bool IsEnabled(string component)
        {
            return "BD".Equals(component);
        }

        public override void Dispose()
        {
        }
    }

    private static Document Doc(string key)
    {
        Document doc = new Document();
        doc.Add(new StringField("key", key, Field.Store.No));
        doc.Add(new NumericDocValuesField("n", 0));
        return doc;
    }

    private delegate void IOAction();

    private static void Run(IOAction action)
    {
        action();
    }

    private static void Await(CountDownLatch latch)
    {
        try
        {
            AssertTrue("timed out", latch.Await(30, TimeUnit.Seconds));
        }
        catch (System.Threading.ThreadInterruptedException e)
        {
            throw new InvalidOperationException(e.Message, e);
        }
    }
}
