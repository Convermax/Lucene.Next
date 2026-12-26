using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Updates a doc-values field that none of the segments being merged contains yet, with the update
/// still in flight when the merge runs, and checks the merged index keeps the update.
/// </summary>
public class TestMergeDuringUnfinishedDocValuesUpdate : LuceneTestCase
{
    public virtual void TestUpdateToFieldNewToSegmentSurvivesConcurrentMerge()
    {
        CountDownLatch held = new CountDownLatch(1);
        CountDownLatch release = new CountDownLatch(1);
        // Pause the "late" update once it has applied its packet, so the merge runs while it is in
        // flight. BD trace reports each applied packet; "done inner apply del packet" is that point.
        InfoStream pauseLateAfterApply = new AnonymousInfoStream(held, release);
        MergePolicy mergeFirstTwoOnRequest = new AnonymousFilterMergePolicy();
        IndexWriterConfig iwc = new IndexWriterConfig()
        {
            Codec = TestUtil.GetDefaultCodec(),
            MergePolicy = mergeFirstTwoOnRequest,
            MergeScheduler = new SerialMergeScheduler(),
            InfoStream = pauseLateAfterApply
        };
        using (Directory dir = new ByteBuffersDirectory())
        using (IndexWriter w = new IndexWriter(dir, iwc))
        {
            // Two segments to merge. "tag" is absent from both.
            Document a = new Document();
            a.Add(new StringField("id", "a", Field.Store.No));
            a.Add(new NumericDocValuesField("num", 0));
            w.AddDocument(a);
            w.Flush();
            w.AddDocument(new Document());
            w.Flush();

            w.UpdateNumericDocValue(new Term("id", "a"), "num", 7);
            Document c = new Document();
            c.Add(new BinaryDocValuesField("tag", new BytesRef("c")));
            w.AddDocument(c);
            w.FlushNextBuffer();

            // Give "a" a "tag" value: a field new to the two segments being merged.
            Task<JavaVoid> lateUpdate = new Task<JavaVoid>(() =>
            {
                w.UpdateBinaryDocValue(new Term("id", "a"), "tag", new BytesRef("a"));
                w.AddDocument(new Document());
                w.FlushNextBuffer();
                return null;
            });
            ThreadWrapper late = new ThreadWrapper(() => lateUpdate.RunSynchronously(SameThreadTaskScheduler.Instance), "late");
            late.Start();
            AssertTrue(held.Await(60, TimeUnit.Seconds));
            try
            {
                w.MaybeMerge();
            }
            finally
            {
                release.CountDown();
                late.Join();
            }

            lateUpdate.GetAwaiter().GetResult();

            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                AssertEquals(4, reader.NumDocs);
                TopDocs hits = new IndexSearcher(reader).Search(new TermQuery(new Term("id", "a")), 1);
                AssertEquals(1, hits.TotalHits.Value);
                int docID = hits.ScoreDocs[0].Doc;
                LeafReaderContext leaf = reader.Leaves[ReaderUtil.GetSubIndex(docID, reader.Leaves)];
                int segDoc = docID - leaf.DocBase;
                NumericDocValues num = leaf.Reader.GetNumericDocValues("num");
                AssertTrue(num.AdvanceExact(segDoc));
                AssertEquals(7, num.LongValue);
                BinaryDocValues tag = leaf.Reader.GetBinaryDocValues("tag");
                AssertTrue(tag.AdvanceExact(segDoc));
                AssertEquals(new BytesRef("a"), tag.BinaryValue);
            }
        }
    }

    private sealed class AnonymousInfoStream(CountDownLatch held, CountDownLatch release) : InfoStream
    {
        public override void Message(string component, string message)
        {
            if (Thread.CurrentThread.GetName().Equals("late") && message.Contains("done inner apply del packet"))
            {
                held.CountDown();
                try
                {
                    release.Await(60, TimeUnit.Seconds);
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new Exception(e.Message, e);
                }
            }
        }

        public override bool IsEnabled(string component)
        {
            return component.Equals("BD");
        }

        public override void Dispose()
        {
        }
    }

    private sealed class AnonymousFilterMergePolicy() : FilterMergePolicy(NoMergePolicy.Instance)
    {
        public override MergeSpecification FindMerges(MergeTrigger? trigger, SegmentInfos infos, IMergeContext context)
        {
            if (trigger != MergeTrigger.Explicit)
            {
                return null;
            }

            MergeSpecification spec = new MergeSpecification();
            spec.Add(new OneMerge(infos.AsList().SubList(0, 2)));
            return spec;
        }
    }
}
