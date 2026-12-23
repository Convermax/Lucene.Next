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
/// Deterministically exercises the doc-values-update merge carry-over path: an update that resolves
/// onto a segment <em>while it is being merged</em> must appear on the merged segment. That
/// carry-over is reconstructed from the source segments at merge commit; the test blocks a merge
/// mid-flight (only its own output, via {@link IOContext#mergeInfo}, so the update's flush is free),
/// applies + resolves updates, then releases the merge.
/// </summary>
public class TestMergeCarryOverFromDisk : LuceneTestCase
{
    public virtual void TestReleasePendingUpdatesWithoutReaderPooling()
    {
        Lucene.Index.IndexWriterConfig conf = new Lucene.Index.IndexWriterConfig().SetReaderPooling(false).SetMergeScheduler(new SerialMergeScheduler()).SetMaxDocValuesOverlays(1);
        using (MergePausingDirectory dir = new MergePausingDirectory(NewDirectory()))
        {
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf))
            {
                // Create two source segments with the same id so each update affects both documents.
                for (int segment = 0; segment < 2; segment++)
                {
                    Lucene.Document.Document document = new Lucene.Document.Document();
                    document.Add(new StringField("id", "0", StringField.Store.NO));
                    document.Add(new NumericDocValuesField("ndv", 0));
                    writer.AddDocument(document);
                    writer.Flush();
                }

                ThreadWrapper merger = new ThreadWrapper(() =>
                {
                    try
                    {
                        writer.ForceMerge(1);
                    }
                    catch (Exception t)
                    {
                        dir.failure.Set(t);
                    }
                }, "forceMerge");
                merger.Start();
                try
                {
                    // Pause the merge until creating the pending update DV delta.
                    AssertTrue(dir.mergeStarted.Await(60, TimeUnit.SECONDS));
                    // Creating the new dv delta files to the two segments with written to disk.
                    writer.UpdateNumericDocValue(new Term("id", "0"), "ndv", 100);
                    writer.Flush();
                    // Crating another update without writing all pending DV updates to disk.
                    writer.UpdateNumericDocValue(new Term("id", "0"), "ndv", 200);
                    writer.AddDocument(new Lucene.Document.Document());
                    // Only flush the empty document buffer, without written DV to disk, to make sure we can
                    // trigger the written DV updates to disk in merge thread.
                    AssertTrue(writer.FlushNextBuffer());
                }
                finally
                {
                    dir.resumeMerge.CountDown();
                    merger.Join(60000);
                }

                AssertFalse(merger.IsAlive());
                AssertNull("forceMerge failed: " + dir.failure.Get(), dir.failure.Get());
                writer.Commit();
                using (DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    AssertEquals(3, reader.NumDocs());
                    int updatedDocs = 0;
                    NumericDocValues values = MultiDocValues.GetNumericValues(reader, "ndv");
                    while (values.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        AssertEquals(200, values.LongValue());
                        updatedDocs++;
                    }
                    // Both two documents must retain the latest value.
                    AssertEquals(2, updatedDocs);
                }
            }
        }
    }

    /// <summary>
    /// Wraps a directory, pausing the first merge output write until the test releases it.
    /// </summary>
    private class MergePausingDirectory : FilterDirectory
    {
        internal readonly CountDownLatch mergeStarted = new CountDownLatch(1);
        internal readonly CountDownLatch resumeMerge = new CountDownLatch(1);
        internal readonly AtomicReference<Exception> failure = new AtomicReference<Exception>();

        internal MergePausingDirectory(Lucene.Store.Directory @in) : base(@in)
        {
        }

        public override Lucene.Store.IndexOutput CreateOutput(string name, IOContext context)
        {
            if (context != null && context.MergeInfo() != null && mergeStarted.GetCount() > 0)
            {
                mergeStarted.CountDown();
                try
                {
                    resumeMerge.Await();
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    Thread.CurrentThread.Interrupt();
                    throw new System.IO.IOException(e.Message, e);
                }
            }

            return base.CreateOutput(name, context);
        }
    }

    private static Lucene.Document.Document Doc(int id, long ndv, string bdv)
    {
        return Doc(id, ndv, bdv, ndv);
    }

    /// <summary>
    /// As {@link #doc(int, long, String)} but with an explicit, possibly multi-valued, snv set.
    /// </summary>
    private static Lucene.Document.Document Doc(int id, long ndv, string bdv, params long[] snv)
    {
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(new StringField("id", Convert.ToString(id), StringField.Store.NO));
        d.Add(new NumericDocValuesField("ndv", ndv));
        d.Add(new BinaryDocValuesField("bdv", new BytesRef(bdv)));
        d.Add(new SortedNumericDocValuesField("svsnv", ndv));
        foreach (long v in snv)
        {
            d.Add(new SortedNumericDocValuesField("snv", v));
        }

        return d;
    }

    public virtual void TestUpdatesResolvedDuringMergeAreCarriedOver()
    {
        MergePausingDirectory dir = new MergePausingDirectory(NewDirectory());
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new ConcurrentMergeScheduler());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);

        // Two segments; the default TieredMergePolicy won't auto-merge two small segments. docs 0-3 are
        // single-valued and should create a NumericDocValues on disk; docs 4-7 are genuinely
        // multi-valued ({i, i+1000}) and should create a SortedNumericDocValues on disk. A doc never
        // updated for snv must keep its whole value set through the merge, while a doc updated for snv
        // (3 and 7 below) collapses to the single update value.
        for (int i = 0; i < 4; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i, i));
        }

        writer.Commit();
        for (int i = 4; i < 8; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i, i, i + 1000));
        }

        writer.Commit();

        // Force the merge on a background thread so we can inject updates while it is paused
        // mid-flight.
        ThreadWrapper merger = new ThreadWrapper(() =>
        {
            try
            {
                writer.ForceMerge(1);
            }
            catch (Exception t)
            {
                dir.failure.CompareAndSet(null, t);
            }
        }, "forceMerge");
        merger.Start();

        // Wait until the merge has opened its readers (its on-disk baseline is fixed) and begun writing
        // output.
        dir.mergeStarted.Await();

        // Update numeric, binary, and sorted-numeric values on docs in the now-merging segments, then
        // resolve them to the segments (and disk) by reopening a reader from the writer.
        writer.UpdateNumericDocValue(new Term("id", "1"), "ndv", 101L);
        writer.UpdateNumericDocValue(new Term("id", "5"), "ndv", 105L);
        writer.UpdateBinaryDocValue(new Term("id", "2"), "bdv", new BytesRef("updated-2"));
        writer.UpdateBinaryDocValue(new Term("id", "6"), "bdv", new BytesRef("updated-6"));
        writer.UpdateSortedNumericDocValue(new Term("id", "3"), "snv", 103L);
        writer.UpdateSortedNumericDocValue(new Term("id", "7"), "snv", 107L);
        writer.UpdateSortedNumericDocValue(new Term("id", "3"), "svsnv", 103L);
        writer.UpdateSortedNumericDocValue(new Term("id", "7"), "svsnv", 107L);
        // Force resolution onto the merging segments (writes DV gens to disk).
        using (DirectoryReader r = DirectoryReader.Open(writer))
        {
            AssertNotNull(r);
        }

        // Let the merge finish; the disk carry-over in commitMergedDeletesAndUpdates runs here.
        dir.resumeMerge.CountDown();
        merger.Join();
        AssertNull("forceMerge failed: " + dir.failure.Get(), dir.failure.Get());

        // Verify every doc in the merged segment: the numeric, binary, and sorted-numeric updates that
        // resolved during the merge landed on exactly their docs, and every untouched doc (including
        // the
        // multi-valued one) kept the value it had before the merge.
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(1, reader.Leaves().Count); // single merged segment
            LeafReader leaf = reader.Leaves()[0].Reader();
            NumericDocValues ndv = leaf.GetNumericDocValues("ndv");
            BinaryDocValues bdv = leaf.GetBinaryDocValues("bdv");
            SortedNumericDocValues svsnv = leaf.GetSortedNumericDocValues("svsnv");
            AssertTrue("single-valued SortedNumericDocValues should be a singleton", DocValues.IsSingleton(svsnv));
            SortedNumericDocValues snv = leaf.GetSortedNumericDocValues("snv");
            AssertFalse("multi-valued SortedNumericDocValues should not be a singleton", DocValues.IsSingleton(snv));
            // docId -> id, so per-doc sorted-numeric value sets can be checked by id (postings iterate
            // per term, not in doc order).
            Dictionary<int, string> idByDoc = new Dictionary<int, string>();
            TermsEnum te = leaf.Terms("id").GetEnumerator();
            BytesRef t;
            while ((t = te.Next()) != null)
            {
                PostingsEnum pe = te.Postings(null, PostingsEnum.NONE);
                for (int d = pe.NextDoc(); d != DocIdSetIterator.NO_MORE_DOCS; d = pe.NextDoc())
                {
                    idByDoc.Put(d, t.Utf8ToString());
                }
            }

            Dictionary<string, long> ndvById = new Dictionary<string, long>();
            Dictionary<string, string> bdvById = new Dictionary<string, string>();
            Dictionary<string, long[]> snvById = new Dictionary<string, long[]>();
            for (int d = 0; d < leaf.MaxDoc(); d++)
            {
                string id = idByDoc.GetValueOrDefault(d);
                AssertTrue(ndv.AdvanceExact(d));
                ndvById.Put(id, ndv.LongValue());
                AssertTrue(bdv.AdvanceExact(d));
                bdvById.Put(id, bdv.BinaryValue().Utf8ToString());
                AssertTrue(snv.AdvanceExact(d)); // doc order, so advanceExact is monotonic
                long[] vals = new long[snv.DocValueCount()];
                for (int i = 0; i < vals.Length; i++)
                {
                    vals[i] = snv.NextValue();
                }

                snvById.Put(id, vals);
            }

            // Every doc must hold exactly its expected value after the merge: the four updated docs carry
            // the new value, and every untouched doc keeps what it had before the merge.
            for (int id = 0; id < 8; id++)
            {
                string key = Convert.ToString(id);
                long expectedNdv = id switch
                {
                    1 => 101L,
                    5 => 105L,
                    _ => id
                };
                AssertEquals("ndv for doc " + id, expectedNdv, (long)ndvById[key]);
                string expectedBdv = id switch
                {
                    2 => "updated-2",
                    6 => "updated-6",
                    _ => "v" + id
                };
                AssertEquals("bdv for doc " + id, expectedBdv, bdvById.GetValueOrDefault(key));
                long[] expectedSnv = id switch
                {
                    3 => new long[] { 103 },
                    7 => new long[] { 107 },
                    _ => id < 4 ? new long[] { id } : new long[] { id, id + 1000 }
                };
                AssertArrayEquals("snv for doc " + id, expectedSnv, snvById.GetValueOrDefault(key));
            }
        }

        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Applies more than {@code maxDocValuesOverlays} updates to one field of a merging segment while
    /// the merge is paused, forcing the sparse overlays to fold (and possibly fold to a dense column)
    /// before the carry-over reads them back. The merged segment must reflect the final value.
    /// </summary>
    public virtual void TestFoldedOverlaysCarriedOverDuringMerge()
    {
        MergePausingDirectory dir = new MergePausingDirectory(NewDirectory());
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new ConcurrentMergeScheduler()) /* small overlay budget so a handful of updates already triggers a fold */ .SetMaxDocValuesOverlays(4);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        // Segment 1 (docs 0-3): single-valued snv, stored as a numeric column. Segment 2 (docs 4-7):
        // multi-valued snv ({i, i+1000}), stored as a sorted-numeric column.
        for (int i = 0; i < 4; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i, i));
        }

        writer.Commit();
        for (int i = 4; i < 8; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i, i, i + 1000));
        }

        writer.Commit();

        ThreadWrapper merger = new ThreadWrapper(() =>
        {
            try
            {
                writer.ForceMerge(1);
            }
            catch (Exception t)
            {
                dir.failure.CompareAndSet(null, t);
            }
        }, "forceMerge");
        merger.Start();
        dir.mergeStarted.Await();

        // Many updates to doc 3 (in the first, merging segment), each resolved separately so it becomes
        // a new overlay generation; well past maxDocValuesOverlays, so folds happen mid-merge. Both a
        // numeric and a sorted-numeric field are folded so the carry-over reads back a folded column of
        // each kind.
        long finalValue = -1;
        long finalSnv = -1;
        for (int v = 0; v < 20; v++)
        {
            finalValue = 1000L + v;
            finalSnv = 2000L + v;
            writer.UpdateNumericDocValue(new Term("id", "3"), "ndv", finalValue);
            writer.UpdateSortedNumericDocValue(new Term("id", "3"), "snv", finalSnv);
            using (DirectoryReader r = DirectoryReader.Open(writer))
            {
                AssertNotNull(r);
            }
        }

        dir.resumeMerge.CountDown();
        merger.Join();
        AssertNull("forceMerge failed: " + dir.failure.Get(), dir.failure.Get());

        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(1, reader.Leaves().Count);
            LeafReader leaf = reader.Leaves()[0].Reader();
            NumericDocValues ndv = leaf.GetNumericDocValues("ndv");
            SortedNumericDocValues snv = leaf.GetSortedNumericDocValues("snv");
            HashSet<long> values = new HashSet<long>();
            HashSet<long> snvValues = new HashSet<long>();
            for (int d = 0; d < leaf.MaxDoc(); d++)
            {
                AssertTrue(ndv.AdvanceExact(d));
                values.Add(ndv.LongValue());
                AssertTrue(snv.AdvanceExact(d));
                for (int i = 0, count = snv.DocValueCount(); i < count; i++)
                {
                    snvValues.Add(snv.NextValue());
                }
            }

            AssertTrue("folded final value " + finalValue + " missing", values.Contains(finalValue));
            AssertTrue("folded final snv " + finalSnv + " missing", snvValues.Contains(finalSnv));
        }

        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// A soft-delete that resolves onto a segment while it is being merged must be carried over, so
    /// the old document is not live on the merged segment. The soft-deletes field is a doc-values
    /// update that need not exist on disk yet, exercising the carry-over of pending updates to a field
    /// absent from the source reader.
    /// </summary>
    public virtual void TestSoftDeleteResolvedDuringMergeIsCarriedOver()
    {
        MergePausingDirectory dir = new MergePausingDirectory(NewDirectory());
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new ConcurrentMergeScheduler()).SetSoftDeletesField("__soft");
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        // Segment 1 (docs 0-3): single-valued snv, stored as a numeric column. Segment 2 (docs 4-7):
        // multi-valued snv ({i, i+1000}), stored as a sorted-numeric column.
        for (int i = 0; i < 4; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i, i));
        }

        writer.Commit();
        for (int i = 4; i < 8; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i, i, i + 1000));
        }

        writer.Commit();

        ThreadWrapper merger = new ThreadWrapper(() =>
        {
            try
            {
                writer.ForceMerge(1);
            }
            catch (Exception t)
            {
                dir.failure.CompareAndSet(null, t);
            }
        }, "forceMerge");
        merger.Start();
        dir.mergeStarted.Await();

        // Replace doc id=1 (in the merging segment): adds a new doc and soft-deletes the old one via a
        // doc-values update to the soft-deletes field. Resolve it onto the merging segment.
        Lucene.Document.Document replacement = Doc(1, 101, "updated-1");
        writer.SoftUpdateDocument(new Term("id", "1"), replacement, new NumericDocValuesField("__soft", 1));
        // Also update a sorted-numeric value on a surviving multi-valued doc (id 5, in segment 2), to
        // confirm the update collapses it to a single value and is carried over alongside the
        // soft-delete.
        writer.UpdateSortedNumericDocValue(new Term("id", "5"), "snv", 205L);
        using (DirectoryReader r = DirectoryReader.Open(writer))
        {
            AssertNotNull(r);
        }

        dir.resumeMerge.CountDown();
        merger.Join();
        AssertNull("forceMerge failed: " + dir.failure.Get(), dir.failure.Get());

        // Exactly one doc with id=1 must be live (the replacement); the old one must be soft-deleted.
        // The replacement doc carries its own snv, and the sorted-numeric update on doc 5 is carried
        // over too.
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            int live = 0;
            bool sawCarriedSnv = false;
            foreach (LeafReaderContext ctx in reader.Leaves())
            {
                LeafReader leaf = ctx.Reader();
                NumericDocValues ndv = leaf.GetNumericDocValues("ndv");
                SortedNumericDocValues snv = leaf.GetSortedNumericDocValues("snv");
                Bits liveDocs = leaf.GetLiveDocs();
                for (int d = 0; d < leaf.MaxDoc(); d++)
                {
                    if (liveDocs != null && liveDocs.Get(d) == false)
                    {
                        continue;
                    }

                    AssertTrue(ndv.AdvanceExact(d));
                    AssertTrue(snv.AdvanceExact(d)); // doc order, so advanceExact is monotonic
                    long[] snvVals = new long[snv.DocValueCount()];
                    for (int i = 0; i < snvVals.Length; i++)
                    {
                        snvVals[i] = snv.NextValue();
                    }

                    if (ndv.LongValue() == 101)
                    {
                        live++;
                        // the replacement doc is in the single-valued segment
                        AssertArrayEquals("replacement doc snv", new long[] { 101 }, snvVals);
                    }
                    // doc 5 (multi-valued base) collapsed to a single value by the carried update
                    if (DummyArrays.Equals(snvVals, new long[] { 205 }))
                    {
                        sawCarriedSnv = true;
                    }
                }
            }

            AssertEquals("exactly one live replacement doc expected", 1, live);
            AssertTrue("carried sorted-numeric update 205 missing", sawCarriedSnv);
        }

        writer.Dispose();
        dir.Dispose();
    }
}
