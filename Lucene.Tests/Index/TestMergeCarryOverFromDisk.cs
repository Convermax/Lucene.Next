using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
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
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(new StringField("id", Convert.ToString(id), StringField.Store.NO));
        d.Add(new NumericDocValuesField("ndv", ndv));
        d.Add(new BinaryDocValuesField("bdv", new BytesRef(bdv)));
        return d;
    }

    public virtual void TestUpdatesResolvedDuringMergeAreCarriedOver()
    {
        MergePausingDirectory dir = new MergePausingDirectory(NewDirectory());
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergeScheduler(new ConcurrentMergeScheduler());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);

        // Two segments; the default TieredMergePolicy won't auto-merge two small segments.
        for (int i = 0; i < 4; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i));
        }

        writer.Commit();
        for (int i = 4; i < 8; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i));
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

        // Update numeric + binary values on docs in the now-merging segments, then resolve them to the
        // segments (and disk) by reopening a reader from the writer.
        writer.UpdateNumericDocValue(new Term("id", "1"), "ndv", 101L);
        writer.UpdateNumericDocValue(new Term("id", "5"), "ndv", 105L);
        writer.UpdateBinaryDocValue(new Term("id", "2"), "bdv", new BytesRef("updated-2"));
        writer.UpdateBinaryDocValue(new Term("id", "6"), "bdv", new BytesRef("updated-6"));
        // Force resolution onto the merging segments (writes DV gens to disk).
        using (DirectoryReader r = DirectoryReader.Open(writer))
        {
            AssertNotNull(r);
        }

        // Let the merge finish; the disk carry-over in commitMergedDeletesAndUpdates runs here.
        dir.resumeMerge.CountDown();
        merger.Join();
        AssertNull("forceMerge failed: " + dir.failure.Get(), dir.failure.Get());

        // Verify the merged segment reflects the numeric + binary updates that resolved during the
        // merge.
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(1, reader.Leaves().Count); // single merged segment
            LeafReader leaf = reader.Leaves()[0].Reader();
            NumericDocValues ndv = leaf.GetNumericDocValues("ndv");
            BinaryDocValues bdv = leaf.GetBinaryDocValues("bdv");
            HashSet<long> ndvValues = new HashSet<long>();
            HashSet<string> bdvValues = new HashSet<string>();
            for (int d = 0; d < leaf.MaxDoc(); d++)
            {
                AssertTrue(ndv.AdvanceExact(d));
                ndvValues.Add(ndv.LongValue());
                AssertTrue(bdv.AdvanceExact(d));
                bdvValues.Add(bdv.BinaryValue().Utf8ToString());
            }

            AssertTrue("carried numeric update 101 missing", ndvValues.Contains(101L));
            AssertTrue("carried numeric update 105 missing", ndvValues.Contains(105L));
            AssertTrue("carried binary update updated-2 missing", bdvValues.Contains("updated-2"));
            AssertTrue("carried binary update updated-6 missing", bdvValues.Contains("updated-6"));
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
        for (int i = 0; i < 4; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i));
        }

        writer.Commit();
        for (int i = 4; i < 8; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i));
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
        // a
        // new overlay generation; well past maxDocValuesOverlays, so folds happen mid-merge.
        long finalValue = -1;
        for (int v = 0; v < 20; v++)
        {
            finalValue = 1000L + v;
            writer.UpdateNumericDocValue(new Term("id", "3"), "ndv", finalValue);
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
            NumericDocValues ndv = reader.Leaves()[0].Reader().GetNumericDocValues("ndv");
            HashSet<long> values = new HashSet<long>();
            for (int d = 0; d < reader.Leaves()[0].Reader().MaxDoc(); d++)
            {
                AssertTrue(ndv.AdvanceExact(d));
                values.Add(ndv.LongValue());
            }

            AssertTrue("folded final value " + finalValue + " missing", values.Contains(finalValue));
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
        for (int i = 0; i < 4; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i));
        }

        writer.Commit();
        for (int i = 4; i < 8; i++)
        {
            writer.AddDocument(Doc(i, i, "v" + i));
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
        using (DirectoryReader r = DirectoryReader.Open(writer))
        {
            AssertNotNull(r);
        }

        dir.resumeMerge.CountDown();
        merger.Join();
        AssertNull("forceMerge failed: " + dir.failure.Get(), dir.failure.Get());

        // Exactly one doc with id=1 must be live (the replacement); the old one must be soft-deleted.
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            int live = 0;
            foreach (LeafReaderContext ctx in reader.Leaves())
            {
                LeafReader leaf = ctx.Reader();
                NumericDocValues ndv = leaf.GetNumericDocValues("ndv");
                Bits liveDocs = leaf.GetLiveDocs();
                for (int d = 0; d < leaf.MaxDoc(); d++)
                {
                    if (liveDocs != null && liveDocs.Get(d) == false)
                    {
                        continue;
                    }

                    AssertTrue(ndv.AdvanceExact(d));
                    if (ndv.LongValue() == 101)
                    {
                        live++;
                    }
                }
            }

            AssertEquals("exactly one live replacement doc expected", 1, live);
        }

        writer.Dispose();
        dir.Dispose();
    }
}
