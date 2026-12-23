using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Search;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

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
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec()).SetMergePolicy(mergeFirstTwoOnRequest).SetMergeScheduler(new SerialMergeScheduler()).SetInfoStream(pauseLateAfterApply);
        using (Lucene.Store.Directory dir = new ByteBuffersDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
        {
            // Two segments to merge. "tag" is absent from both.
            Lucene.Document.Document a = new Lucene.Document.Document();
            a.Add(new StringField("id", "a", Field.Store.NO));
            a.Add(new NumericDocValuesField("num", 0));
            w.AddDocument(a);
            w.Flush();
            w.AddDocument(new Lucene.Document.Document());
            w.Flush();

            w.UpdateNumericDocValue(new Term("id", "a"), "num", 7);
            Lucene.Document.Document c = new Lucene.Document.Document();
            c.Add(new BinaryDocValuesField("tag", new BytesRef("c")));
            w.AddDocument(c);
            w.FlushNextBuffer();

            // Give "a" a "tag" value: a field new to the two segments being merged.
            FutureTask<DummyVoid> lateUpdate = new FutureTask<DummyVoid>((Callable<DummyVoid>)(() =>
            {
                w.UpdateBinaryDocValue(new Term("id", "a"), "tag", new BytesRef("a"));
                w.AddDocument(new Lucene.Document.Document());
                w.FlushNextBuffer();
                return null;
            }));
            ThreadWrapper late = new ThreadWrapper(lateUpdate.Run, "late");
            late.Start();
            AssertTrue(held.Await(60, TimeUnit.SECONDS));
            try
            {
                w.MaybeMerge();
            }
            finally
            {
                release.CountDown();
                late.Join();
            }

            lateUpdate.Get();

            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                AssertEquals(4, reader.NumDocs());
                TopDocs hits = new IndexSearcher(reader).Search(new TermQuery(new Term("id", "a")), 1);
                AssertEquals(1, hits.totalHits.value);
                int docID = hits.scoreDocs[0].doc;
                LeafReaderContext leaf = reader.Leaves()[ReaderUtil.SubIndex(docID, reader.Leaves())];
                int segDoc = docID - leaf.docBase;
                NumericDocValues num = leaf.Reader().GetNumericDocValues("num");
                AssertTrue(num.AdvanceExact(segDoc));
                AssertEquals(7, num.LongValue());
                BinaryDocValues tag = leaf.Reader().GetBinaryDocValues("tag");
                AssertTrue(tag.AdvanceExact(segDoc));
                AssertEquals(new BytesRef("a"), tag.BinaryValue());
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
                    release.Await(60, TimeUnit.SECONDS);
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

    private sealed class AnonymousFilterMergePolicy() : FilterMergePolicy(NoMergePolicy.INSTANCE)
    {
        public override MergeSpecification FindMerges(MergeTrigger? trigger, SegmentInfos infos, MergeContext context)
        {
            if (trigger != MergeTrigger.EXPLICIT)
            {
                return null;
            }

            MergeSpecification spec = new MergeSpecification();
            spec.Add(new OneMerge(infos.AsList().SubList(0, 2)));
            return spec;
        }
    }
}
