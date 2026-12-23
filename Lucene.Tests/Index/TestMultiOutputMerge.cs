using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Analysis;
using Lucene.Search;
using Lucene.Analysis.Standard;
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
/// Tests for merges that produce several output segments.
/// </summary>
public class TestMultiOutputMerge : LuceneTestCase
{
    private static readonly int OUTPUTS = 3;
    private static readonly int SEGMENTS = 4;
    private static readonly int PER_SEGMENT = 120;
    private static readonly string SOFT = "soft_deleted";

    private Analyzer analyzer;
    private CountDownLatch mergeStarted;
    private CountDownLatch proceed;
    private volatile bool enabled;

    public override void SetUp()
    {
        base.SetUp();
        analyzer = new MockAnalyzer(Random());
        mergeStarted = new CountDownLatch(1);
        proceed = new CountDownLatch(1);
        enabled = false;
    }

    /// <summary>
    /// Segment boundaries are explicit, so every input segment holds at least OUTPUTS docs.
    /// </summary>
    private Lucene.Index.IndexWriterConfig NoAutoFlush()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        iwc.SetRAMBufferSizeMB(64);
        return iwc;
    }

    private Lucene.Index.IndexWriterConfig Config()
    {
        Lucene.Index.IndexWriterConfig iwc = NoAutoFlush();
        // A contiguous doc range is a contiguous key range only when sorted.
        iwc.SetIndexSort(new Sort(new SortField("sort", SortField.Type.STRING)));
        iwc.SetMergePolicy(new PartitioningMergePolicy(this));
        return iwc;
    }

    private static Lucene.Document.Document Doc(string id, long val)
    {
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(new StringField("id", id, Field.Store.NO));
        d.Add(new SortedDocValuesField("sort", new BytesRef(id)));
        d.Add(new StoredField("id", id));
        d.Add(new NumericDocValuesField("val", val));
        return d;
    }

    /// <summary>
    /// A document whose vector is derived from its id, so a mismatch after a merge is detectable.
    /// </summary>
    private static Lucene.Document.Document VectorDoc(string id, float[] vector)
    {
        Lucene.Document.Document d = Doc(id, 0);
        d.Add(new KnnFloatVectorField("vec", vector, VectorSimilarityFunction.EUCLIDEAN));
        return d;
    }

    private static float[] VectorFor(int seg, int d)
    {
        return new float[] { seg, d, (float)(seg * PER_SEGMENT + d) };
    }

    /// <summary>
    /// Every value here is derived from {@code ord}, so any value that ends up on the wrong document
    /// after a partitioned merge is a mismatch rather than merely a plausible-looking number.
    /// </summary>
    private static Lucene.Document.Document EveryTypeDoc(string id, int ord)
    {
        Lucene.Document.Document d = new Lucene.Document.Document();
        d.Add(new StringField("id", id, Field.Store.NO));
        d.Add(new StoredField("id", id));
        d.Add(new SortedDocValuesField("sort", new BytesRef(id)));

        // postings with positions, offsets and norms, plus term vectors
        FieldType text = new FieldType(TextField.TYPE_NOT_STORED);
        text.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS);
        text.SetStoreTermVectors(true);
        text.SetStoreTermVectorPositions(true);
        text.SetStoreTermVectorOffsets(true);
        text.Freeze();
        d.Add(new Lucene.Document.Field("text", TextFor(ord), text));

        d.Add(new NumericDocValuesField("num", ord));
        d.Add(new BinaryDocValuesField("bin", new BytesRef(BinFor(ord))));
        d.Add(new SortedSetDocValuesField("sset", new BytesRef(BinFor(ord))));
        d.Add(new SortedSetDocValuesField("sset", new BytesRef("shared")));
        d.Add(new SortedNumericDocValuesField("snum", ord));
        d.Add(new SortedNumericDocValuesField("snum", ord + 1L));
        // a doc-values field carrying a skip index, which the range-restricting producer passes through
        d.Add(NumericDocValuesField.IndexedField("skip", ord));

        d.Add(new IntPoint("point", ord));
        d.Add(new LongPoint("point2d", ord, -ord));

        d.Add(new KnnFloatVectorField("vec", FloatVecFor(ord), VectorSimilarityFunction.EUCLIDEAN));
        d.Add(new KnnByteVectorField("bvec", ByteVecFor(ord), VectorSimilarityFunction.EUCLIDEAN));
        return d;
    }

    /// <summary>
    /// Float vectors, document by document, which assertReaderEquals does not cover.
    /// </summary>
    private static void AssertVectorsEqual(LeafReader expected, LeafReader actual)
    {
        FloatVectorValues left = expected.GetFloatVectorValues("vec");
        FloatVectorValues right = actual.GetFloatVectorValues("vec");
        AssertEquals("one side has vectors and the other does not", left == null, right == null);
        if (left == null)
        {
            return;
        }

        AssertEquals("vector count", left.Size(), right.Size());
        AssertEquals("vector dimension", left.Dimension(), right.Dimension());
        KnnVectorValues.DocIndexIterator l = left.GetEnumerator();
        KnnVectorValues.DocIndexIterator r = right.GetEnumerator();
        for (int doc = l.NextDoc(); doc != KnnVectorValues.DocIndexIterator.NO_MORE_DOCS; doc = l.NextDoc())
        {
            AssertEquals("vectors on different documents", doc, r.NextDoc());
            AssertArrayEquals("vector on doc " + doc, left.VectorValue(l.Index()), right.VectorValue(r.Index()), 0F);
        }

        AssertEquals("the other side has more vectors", KnnVectorValues.DocIndexIterator.NO_MORE_DOCS, r.NextDoc());
    }

    /// <summary>
    /// The ordinal an id was generated from, so a reference document can be rebuilt from it.
    /// </summary>
    private static int OrdOf(string id)
    {
        string[] parts = id.Split("-");
        return int.Parse(parts[1]) * PER_SEGMENT + int.Parse(parts[2]);
    }

    private static string TextFor(int ord)
    {
        return "shared term ord" + ord;
    }

    private static string BinFor(int ord)
    {
        return String.Format(Locale.ROOT, "bin-{0:D6}", ord);
    }

    private static float[] FloatVecFor(int ord)
    {
        return new float[] { ord, -ord, ord * 0.5F };
    }

    private static byte[] ByteVecFor(int ord)
    {
        return new byte[] { (byte)ord, (byte)-ord, (byte)(ord / 2) };
    }

    private static string Id(int seg, int d)
    {
        return String.Format(Locale.ROOT, "id-{0:D2}-{1:D4}", seg, d);
    }

    /// <summary>
    /// Every live document's stored id.
    /// </summary>
    private static IList<string> LiveIds(DirectoryReader r)
    {
        IList<string> @out = new List<string>();
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            StoredFields sf = ctx.Reader().StoredFields();
            Bits live = ctx.Reader().GetLiveDocs();
            for (int d = 0; d < ctx.Reader().MaxDoc(); d++)
            {
                if (live == null || live.Get(d))
                {
                    @out.Add(sf.Document(d).Get("id"));
                }
            }
        }

        return @out;
    }

    private static void AssertEachOutputSorted(DirectoryReader r)
    {
        foreach (LeafReaderContext ctx in r.Leaves())
        {
            StoredFields sf = ctx.Reader().StoredFields();
            string prev = null;
            for (int d = 0; d < ctx.Reader().MaxDoc(); d++)
            {
                string v = sf.Document(d).Get("id");
                if (prev != null)
                {
                    AssertTrue("output not index-sorted: " + prev + " then " + v, v.CompareTo(prev) >= 0);
                }

                prev = v;
            }
        }
    }

    /// <summary>
    /// A merge producing several outputs keeps every document exactly once.
    /// </summary>
    public virtual void TestProducesMultipleOutputs()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            HashSet<string> expected = new HashSet<string>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, Config()))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(Doc(Id(seg, d), 0));
                        expected.Add(Id(seg, d));
                    }

                    w.Flush();
                }

                w.Commit();
                enabled = true;
                proceed.CountDown();
                w.MaybeMerge();
            }

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                AssertTrue("expected several outputs, got " + r.Leaves().Count, r.Leaves().Count > 1);
                IList<string> live = LiveIds(r);
                AssertEquals(expected.Count, live.Count);
                AssertEquals(expected, new HashSet<string>(live));
                AssertEachOutputSorted(r);
            }
        }
    }

    /// <summary>
    /// Routes the same partitioned merge through the full-flush path.
    /// </summary>
    private class FullFlushPartitioningMergePolicy(TestMultiOutputMerge pclass) : PartitioningMergePolicy(pclass)
    {
        public override MergeSpecification FindMerges(MergeTrigger? t, SegmentInfos infos, MergeContext ctx)
        {
            return null; // so the outputs can only come from the full flush
        }

        public override MergeSpecification FindFullFlushMerges(MergeTrigger t, SegmentInfos infos, MergeContext ctx)
        {
            return base.FindMerges(t, infos, ctx);
        }
    }

    private Lucene.Index.IndexWriterConfig FullFlushConfig()
    {
        Lucene.Index.IndexWriterConfig iwc = Config();
        iwc.SetMergePolicy(new FullFlushPartitioningMergePolicy(this));
        iwc.SetMaxFullFlushMergeWaitMillis(30_000);
        return iwc;
    }

    /// <summary>
    /// A commit applies the merge it waited for to the commit point, every output of it.
    /// </summary>
    public virtual void TestPartitionedMergeOnCommit()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            HashSet<string> expected = new HashSet<string>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, FullFlushConfig()))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(Doc(Id(seg, d), 0));
                        expected.Add(Id(seg, d));
                    }

                    w.Flush();
                }

                enabled = true;
                proceed.CountDown();
                w.Commit();
            }

            TestUtil.CheckIndex(dir);

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                AssertEquals(OUTPUTS, r.Leaves().Count);
                IList<string> live = LiveIds(r);
                AssertEquals(expected.Count, live.Count);
                AssertEquals(expected, new HashSet<string>(live));
                AssertEachOutputSorted(r);
            }
        }
    }

    /// <summary>
    /// The same, for the reader a full flush opens, which merges on refresh.
    /// </summary>
    public virtual void TestPartitionedMergeOnRefresh()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            HashSet<string> expected = new HashSet<string>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, FullFlushConfig()))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(Doc(Id(seg, d), 0));
                        expected.Add(Id(seg, d));
                    }

                    w.Flush();
                }

                enabled = true;
                proceed.CountDown();
                using (DirectoryReader r = DirectoryReader.Open(w))
                {
                    AssertEquals(OUTPUTS, r.Leaves().Count);
                    IList<string> live = LiveIds(r);
                    AssertEquals(expected.Count, live.Count);
                    AssertEquals(expected, new HashSet<string>(live));
                    AssertEachOutputSorted(r);
                }
            }

            TestUtil.CheckIndex(dir);
        }
    }

    /// <summary>
    /// {@link IndexWriter#addIndexes(CodecReader...)} merges on a path that writes one segment.
    /// </summary>
    public virtual void TestAddIndexesRefusesAPartitionedMerge()
    {
        using (Lucene.Store.Directory src = NewDirectory())
        using (Lucene.Store.Directory dest = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(src, NewIndexWriterConfig(analyzer)))
            {
                for (int d = 0; d < PER_SEGMENT; d++)
                {
                    w.AddDocument(Doc(Id(0, d), 0));
                }
            }

            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
            iwc.SetMergePolicy(new AnonymousMergePolicy());

            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dest, iwc))
            using (DirectoryReader r = DirectoryReader.Open(src))
            {
                CodecReader[] readers = new CodecReader[r.Leaves().Count];
                for (int i = 0; i < readers.Length; i++)
                {
                    readers[i] = SlowCodecReaderWrapper.Wrap(r.Leaves()[i].Reader());
                }

                ExpectThrows<NotSupportedException>(typeof(NotSupportedException), () => w.AddIndexes(readers));
            }
        }
    }

    private sealed class AnonymousMergePolicy() : MergePolicy
    {
        public override MergeSpecification FindMerges(params CodecReader[] readers)
        {
            MergeSpecification spec = new MergeSpecification();
            spec.Add(new AnonymousOneMerge(readers));
            return spec;
        }

        private sealed class AnonymousOneMerge(params CodecReader[] readers) : OneMerge(readers)
        {
            public override bool IsPartitioned()
            {
                return true;
            }

            public override DocRangePartitions GetDocRangePartitions(IList<CodecReader> rs)
            {
                int[][] parts = new int[rs.Count][];
                for (int i = 0; i < rs.Count; i++)
                {
                    int maxDoc = rs[i].MaxDoc();
                    parts[i] = new int[] { 0, maxDoc / 2, maxDoc };
                }

                return DocRangePartitions.Of(parts);
            }
        }

        public override MergeSpecification FindMerges(MergeTrigger? t, SegmentInfos infos, MergeContext ctx)
        {
            return null;
        }

        public override MergeSpecification FindForcedMerges(SegmentInfos i, int m, IDictionary<SegmentCommitInfo, bool> s, MergeContext c)
        {
            return null;
        }

        public override MergeSpecification FindForcedDeletesMerges(SegmentInfos i, MergeContext c)
        {
            return null;
        }
    }

    /// <summary>
    /// An output emptied by deletes that arrive mid-merge is dropped from the index, but its documents
    /// are still live in the commit point, so the commit keeps the inputs.
    /// </summary>
    public virtual void TestOutputDroppedDuringCommitKeepsTheInputs()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            HashSet<string> expected = new HashSet<string>();
            IList<string> doomed = new List<string>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, FullFlushConfig()))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(Doc(Id(seg, d), 0));
                        expected.Add(Id(seg, d));
                    }

                    w.Flush();
                }

                // The documents the middle output will hold: an input is in index-sort order, so the
                // policy's even cut makes that its middle third.
                using (DirectoryReader r = DirectoryReader.Open(w))
                {
                    foreach (LeafReaderContext ctx in r.Leaves())
                    {
                        StoredFields sf = ctx.Reader().StoredFields();
                        int maxDoc = ctx.Reader().MaxDoc();
                        for (int d = maxDoc / OUTPUTS; d < 2 * maxDoc / OUTPUTS; d++)
                        {
                            doomed.Add(sf.Document(d).Get("id"));
                        }
                    }
                }

                AssertFalse(doomed.IsEmpty());

                ThreadWrapper deleter = new ThreadWrapper(() =>
                {
                    try
                    {
                        mergeStarted.Await();
                        foreach (string id in doomed)
                        {
                            w.DeleteDocuments(new Term("id", id));
                        }
                        // Force the deletes to resolve against the merging segments, so they are
                        // carried over to the output that owns them.
                        DirectoryReader.Open(w).Dispose();
                    }
                    catch (Exception t)
                    {
                        throw new InvalidOperationException(t.Message, t);
                    }
                    finally
                    {
                        proceed.CountDown();
                    }
                });
                deleter.Start();
                enabled = true;
                w.Commit();
                deleter.Join();

                // Read before closing the writer, which would commit the deletes too.
                using (DirectoryReader r = DirectoryReader.Open(dir))
                {
                    IList<string> live = LiveIds(r);
                    AssertEquals("no document may be duplicated", live.Count, new HashSet<string>(live).Count);
                    AssertEquals(expected, new HashSet<string>(live));
                }
            }

            TestUtil.CheckIndex(dir);
        }
    }

    /// <summary>
    /// Deletes arriving after the merge snapshot must land on the output owning the doc.
    /// </summary>
    public virtual void TestConcurrentDeletes()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            HashSet<string> expected = new HashSet<string>();
            IList<string> deleted = new List<string>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, Config()))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(Doc(Id(seg, d), 0));
                        expected.Add(Id(seg, d));
                    }

                    w.Flush();
                }

                w.Commit();
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 5; d < PER_SEGMENT; d += 17)
                    {
                        deleted.Add(Id(seg, d));
                    }
                }

                expected.RemoveAll(deleted);

                ThreadWrapper deleter = new ThreadWrapper(() =>
                {
                    try
                    {
                        mergeStarted.Await();
                        foreach (string id in deleted)
                        {
                            w.DeleteDocuments(new Term("id", id));
                        }
                        // Force the buffered deletes to resolve against the merging
                        // segments so they must be carried over.
                        DirectoryReader.Open(w).Dispose();
                    }
                    catch (Exception t)
                    {
                        throw new InvalidOperationException(t.Message, t);
                    }
                    finally
                    {
                        proceed.CountDown();
                    }
                });
                deleter.Start();
                enabled = true;
                w.MaybeMerge();
                deleter.Join();
            }

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                IList<string> live = LiveIds(r);
                AssertEquals("no document may be duplicated", live.Count, new HashSet<string>(live).Count);
                AssertEquals(expected, new HashSet<string>(live));
                AssertEachOutputSorted(r);
            }
        }
    }

    /// <summary>
    /// Doc-values updates arriving mid-merge must be remapped to the owning output.
    /// </summary>
    public virtual void TestConcurrentDocValuesUpdates()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Dictionary<string, long> expected = new Dictionary<string, long>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, Config()))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(Doc(Id(seg, d), 1));
                        expected.Put(Id(seg, d), 1L);
                    }

                    w.Flush();
                }

                w.Commit();

                IList<string> updates = new List<string>();
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 7; d < PER_SEGMENT; d += 19)
                    {
                        updates.Add(Id(seg, d));
                    }
                }

                updates.ForEach(id => expected.Put(id, 42L));

                ThreadWrapper updater = new ThreadWrapper(() =>
                {
                    try
                    {
                        mergeStarted.Await();
                        foreach (string id in updates)
                        {
                            w.UpdateNumericDocValue(new Term("id", id), "val", 42L);
                        }

                        DirectoryReader.Open(w).Dispose();
                    }
                    catch (Exception t)
                    {
                        throw new InvalidOperationException(t.Message, t);
                    }
                    finally
                    {
                        proceed.CountDown();
                    }
                });
                updater.Start();
                enabled = true;
                w.MaybeMerge();
                updater.Join();
            }

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    StoredFields sf = ctx.Reader().StoredFields();
                    NumericDocValues dv = ctx.Reader().GetNumericDocValues("val");
                    Bits live = ctx.Reader().GetLiveDocs();
                    for (int d = 0; d < ctx.Reader().MaxDoc(); d++)
                    {
                        if (live != null && live.Get(d) == false)
                        {
                            continue;
                        }

                        string id = sf.Document(d).Get("id");
                        AssertNotNull(dv);
                        AssertTrue("no value for " + id, dv.AdvanceExact(d));
                        AssertEquals("wrong value for " + id, (long)expected[id], dv.LongValue());
                    }
                }
            }
        }
    }

    /// <summary>
    /// Soft deletes must be accounted per output, not for the merge as a whole.
    /// </summary>
    public virtual void TestSoftDeletes()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = Config();
            iwc.SetSoftDeletesField(SOFT);
            iwc.SetMergePolicy(new SoftDeletesRetentionMergePolicy(SOFT, () => MatchAllDocsQuery.INSTANCE, new PartitioningMergePolicy(this)));
            HashSet<string> originals = new HashSet<string>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(Doc(Id(seg, d), 0));
                        originals.Add(Id(seg, d));
                    }

                    w.Flush();
                }

                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 3; d < PER_SEGMENT; d += 23)
                    {
                        Lucene.Document.Document tomb = Doc(Id(seg, d), 0);
                        tomb.Add(new NumericDocValuesField(SOFT, 1));
                        w.SoftUpdateDocument(new Term("id", Id(seg, d)), tomb, new NumericDocValuesField(SOFT, 1));
                    }
                }

                w.Commit();
                enabled = true;
                proceed.CountDown();
                w.MaybeMerge();
            }

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                AssertTrue(r.Leaves().Count > 1);
                // Retention keeps tombstones, so ids may repeat; nothing may be lost.
                AssertTrue(new HashSet<string>(LiveIds(r)).ContainsAll(originals));
            }
        }
    }

    /// <summary>
    /// A wrapper that keeps soft-deleted documents keeps hard-deleted ones with them. Those must not
    /// reach an output: the merge is the last chance to drop them, and nothing downstream knows they
    /// were deleted.
    /// </summary>
    public virtual void TestHardDeletesDoNotSurviveRetention()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = Config();
            iwc.SetSoftDeletesField(SOFT);
            iwc.SetMergePolicy(new SoftDeletesRetentionMergePolicy(SOFT, () => MatchAllDocsQuery.INSTANCE, new PartitioningMergePolicy(this)));
            HashSet<string> hardDeleted = new HashSet<string>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(Doc(Id(seg, d), 0));
                    }

                    w.Flush();
                }
                // The document has to be soft-deleted AND hard-deleted: retention keeps it for the
                // first reason, and the merge has to drop it for the second.
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 3; d < PER_SEGMENT; d += 23)
                    {
                        Lucene.Document.Document tomb = Doc(Id(seg, d), 0);
                        tomb.Add(new NumericDocValuesField(SOFT, 1));
                        w.SoftUpdateDocument(new Term("id", Id(seg, d)), tomb, new NumericDocValuesField(SOFT, 1));
                    }

                    w.Commit();
                    for (int d = 3; d < PER_SEGMENT; d += 46)
                    {
                        w.DeleteDocuments(new Term("id", Id(seg, d)));
                        hardDeleted.Add(Id(seg, d));
                    }
                }

                w.Commit();
                enabled = true;
                proceed.CountDown();
                w.MaybeMerge();
            }

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                HashSet<string> live = new HashSet<string>(LiveIds(r));
                foreach (string id in hardDeleted)
                {
                    AssertFalse("hard-deleted " + id + " came back", live.Contains(id));
                }
            }
        }
    }

    /// <summary>
    /// A malformed partition spec must be rejected, not silently corrupt the index.
    /// </summary>
    public virtual void TestRejectsBadPartitions()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = Config();
            iwc.SetMergePolicy(new BadPartitioningMergePolicy(this));
            // Serial, so the validation failure surfaces on this thread rather than
            // on a merge thread where the assertion could not observe it.
            iwc.SetMergeScheduler(new SerialMergeScheduler());
            Exception caught = null;
            try
            {
                using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
                {
                    for (int seg = 0; seg < 2; seg++)
                    {
                        for (int d = 0; d < 20; d++)
                        {
                            w.AddDocument(Doc(Id(seg, d), 0));
                        }

                        w.Flush();
                    }

                    w.Commit();
                    enabled = true;
                    proceed.CountDown();
                    try
                    {
                        w.MaybeMerge();
                    }
                    catch (Exception t)
                    {
                        caught = t;
                    }

                    w.Rollback();
                }
            }
            catch (Exception t)
            {
                if (caught == null)
                {
                    caught = t;
                }
            }

            AssertNotNull("a malformed partition spec must be rejected", caught);
            bool sawIae = false;
            for (Exception t = caught; t != null; t = t.GetCause())
            {
                if (t is ArgumentException)
                {
                    sawIae = true;
                    break;
                }
            }

            AssertTrue("expected IllegalArgumentException in the cause chain, got " + caught, sawIae);
        }
    }

    /// <summary>
    /// The shape a partitioning must have is checked where it is built, before any merge runs.
    /// </summary>
    public virtual void TestDocRangePartitionsChecksItsShape()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => DocRangePartitions.Of(new int[][] { new int[] { 0 } }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => DocRangePartitions.Of(new int[0][]));
        // One input split into two outputs, the other into three.
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => DocRangePartitions.Of(new int[][] { new int[] { 0, 5, 10 }, new int[] { 0, 3, 6, 9 } }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => DocRangePartitions.Of(new int[][] { new int[] { 1, 5, 10 } }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => DocRangePartitions.Of(new int[][] { new int[] { 0, 7, 5 } }));

        int[][] boundaries = new int[][] { new int[] { 0, 5, 10 }, new int[] { 0, 4, 8 } };
        DocRangePartitions partitions = DocRangePartitions.Of(boundaries);
        // Taken by value, so a policy that keeps the array it passed cannot change the split.
        boundaries[0][1] = 9;
        AssertEquals(2, partitions.InputCount());
        AssertEquals(2, partitions.OutputCount());
        AssertEquals(0, partitions.Start(0, 0));
        AssertEquals(5, partitions.End(0, 0));
        AssertEquals(5, partitions.Start(0, 1));
        AssertEquals(10, partitions.End(0, 1));
        AssertEquals(4, partitions.End(1, 0));
    }

    /// <summary>
    /// An IOException while writing one of the outputs must leave the index exactly as it was: a
    /// partitioned merge is all-or-nothing, like any other merge.
    /// </summary>
    public virtual void TestIOExceptionWritingAnOutput()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            HashSet<string> committed = new HashSet<string>();
            Lucene.Index.IndexWriterConfig iwc = Config();
            iwc.SetMergeScheduler(new SerialMergeScheduler());
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
            for (int seg = 0; seg < SEGMENTS; seg++)
            {
                for (int d = 0; d < PER_SEGMENT; d++)
                {
                    w.AddDocument(Doc(Id(seg, d), 0));
                    committed.Add(Id(seg, d));
                }

                w.Flush();
            }

            w.Commit();

            AtomicBoolean fired = new AtomicBoolean();
            if (dir is MockDirectoryWrapper mock)
            {
                // Fail once, partway through writing the partitioned outputs.
                mock.FailOn(new AnonymousMockDirectoryWrapper(fired));
            }

            enabled = true;
            proceed.CountDown();
            try
            {
                w.MaybeMerge();
            }
            catch (Exception _)
            {
                // the injected failure may surface here
            }

            if (dir is MockDirectoryWrapper)
            {
                AssertTrue("the failure must actually have been injected", fired.Get());
            }
            // The injected Failure disables itself after firing once.
            try
            {
                w.Rollback();
            }
            catch (Exception _)
            {
                // writer may already be tragically closed by the injected failure
            }

            // Whatever happened, the committed index must still be intact and valid.
            TestUtil.CheckIndex(dir);
            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                IList<string> live = LiveIds(r);
                AssertEquals("no document may be duplicated", live.Count, new HashSet<string>(live).Count);
                AssertEquals(committed, new HashSet<string>(live));
            }
        }
    }

    private sealed class AnonymousMockDirectoryWrapper(AtomicBoolean fired) : MockDirectoryWrapper.Failure
    {
        public override void Eval(MockDirectoryWrapper d)
        {
            if (fired.Get())
            {
                return;
            }

            if (CallStackContains(typeof(IndexWriter), "MultiOutputMergeMiddle"))
            {
                fired.Set(true);
                throw new System.IO.IOException("injected while writing a partitioned output");
            }
        }
    }

    /// <summary>
    /// rollback() while a partitioned merge is in flight must revert to the last commit.
    /// </summary>
    public virtual void TestRollbackDuringPartitionedMerge()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            HashSet<string> committed = new HashSet<string>();
            Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, Config());
            for (int seg = 0; seg < SEGMENTS; seg++)
            {
                for (int d = 0; d < PER_SEGMENT; d++)
                {
                    w.AddDocument(Doc(Id(seg, d), 0));
                    committed.Add(Id(seg, d));
                }

                w.Flush();
            }

            w.Commit();

            ThreadWrapper roller = new ThreadWrapper(() =>
            {
                try
                {
                    mergeStarted.Await();
                    // Release the merge first: rollback() waits for in-flight
                    // merges, so holding it parked here would deadlock.
                    proceed.CountDown();
                    w.Rollback();
                }
                catch (Exception _)
                {
                    // rollback races the merge; either ordering is acceptable
                }
            });
            roller.Start();
            enabled = true;
            try
            {
                w.MaybeMerge();
            }
            catch (Exception _)
            {
                // may surface the abort
            }

            roller.Join();
            try
            {
                w.Dispose();
            }
            catch (Exception _)
            {
            }

            TestUtil.CheckIndex(dir);
            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                IList<string> live = LiveIds(r);
                AssertEquals("no document may be duplicated", live.Count, new HashSet<string>(live).Count);
                AssertEquals("rollback must restore the committed state", committed, new HashSet<string>(live));
            }
        }
    }

    /// <summary>
    /// A wrapper that drops the partitioning must fail loudly, not silently make one segment.
    /// </summary>
    public virtual void TestWrappingMustPreservePartitioning()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = Config();
            iwc.SetMergeScheduler(new SerialMergeScheduler());
            iwc.SetMergePolicy(new OneMergeWrappingMergePolicy(new PartitioningMergePolicy(this), toWrap => /* Deliberately forgets to forward isPartitioned(). */ new AnonymousMergePolicy1(toWrap)));
            Exception caught = null;
            try
            {
                using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
                {
                    for (int seg = 0; seg < 2; seg++)
                    {
                        for (int d = 0; d < 20; d++)
                        {
                            w.AddDocument(Doc(Id(seg, d), 0));
                        }

                        w.Flush();
                    }

                    w.Commit();
                    enabled = true;
                    proceed.CountDown();
                    try
                    {
                        w.MaybeMerge();
                    }
                    catch (Exception t)
                    {
                        caught = t;
                    }

                    w.Rollback();
                }
            }
            catch (Exception t)
            {
                if (caught == null)
                {
                    caught = t;
                }
            }

            AssertNotNull("dropping the partitioning must be reported", caught);
            bool sawIse = false;
            for (Exception t = caught; t != null; t = t.GetCause())
            {
                if (t is InvalidOperationException && t.GetMessage() != null && t.GetMessage().Contains("dropped the partitioning"))
                {
                    sawIse = true;
                    break;
                }
            }

            AssertTrue("expected the wrapping check to fire, got " + caught, sawIse);
        }
    }

    private sealed class AnonymousMergePolicy1(MergePolicy.OneMerge toWrap) : MergePolicy.OneMerge(toWrap.segments)
    {
        public override CodecReader WrapForMerge(CodecReader reader)
        {
            return toWrap.WrapForMerge(reader);
        }
    }

    /// <summary>
    /// FilterOneMerge forwards partitioning, so wrapping through it still produces k outputs.
    /// </summary>
    public virtual void TestFilterOneMergePreservesPartitioning()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = Config();
            iwc.SetMergePolicy(new OneMergeWrappingMergePolicy(new PartitioningMergePolicy(this), x => new MergePolicy.FilterOneMerge(x)));
            HashSet<string> expected = new HashSet<string>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(Doc(Id(seg, d), 0));
                        expected.Add(Id(seg, d));
                    }

                    w.Flush();
                }

                w.Commit();
                enabled = true;
                proceed.CountDown();
                w.MaybeMerge();
            }

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                AssertTrue("wrapping through FilterOneMerge must keep several outputs", r.Leaves().Count > 1);
                AssertEquals(expected, new HashSet<string>(LiveIds(r)));
            }
        }
    }

    // ------------------------------------------------------------------

    /// <summary>
    /// Vector fields survive a partitioned merge without the KNN format knowing about partitioning.
    ///
    /// <p>Nothing narrows vector values by document range, so each output reads every input's vectors
    /// and keeps the ones its range owns. Its graph is then built from scratch: a graph is reused only
    /// when a reader's deleted fraction is small, and an output of a k-way split presents everything
    /// outside its own range as deleted, which for any k &gt; 1 is at least half the segment.
    /// </summary>
    public virtual void TestVectorsSurvivePartitionedMerge()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Dictionary<string, float[]> expected = new Dictionary<string, float[]>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, Config()))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        float[] vector = VectorFor(seg, d);
                        w.AddDocument(VectorDoc(Id(seg, d), vector));
                        expected.Put(Id(seg, d), vector);
                    }

                    w.Flush();
                }

                w.Commit();
                enabled = true;
                proceed.CountDown();
                w.MaybeMerge();
            }

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                AssertTrue("expected several outputs, got " + r.Leaves().Count, r.Leaves().Count > 1);

                // Every vector is present exactly once, still attached to its own document.
                Dictionary<string, float[]> found = new Dictionary<string, float[]>();
                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    StoredFields sf = ctx.Reader().StoredFields();
                    FloatVectorValues values = ctx.Reader().GetFloatVectorValues("vec");
                    AssertNotNull("output lost the vector field entirely", values);
                    KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
                    for (int doc = it.NextDoc(); doc != KnnVectorValues.DocIndexIterator.NO_MORE_DOCS; doc = it.NextDoc())
                    {
                        string id = sf.Document(doc).Get("id");
                        AssertNull("vector for " + id + " appeared in two outputs", found.Put(id, null));
                        AssertArrayEquals("vector changed for " + id, expected.GetValueOrDefault(id), values.VectorValue(it.Index()), 0F);
                    }
                }

                AssertEquals(expected.KeySet(), found.KeySet());

                // And the rebuilt graphs are searchable. Deliberately not asserting which document comes
                // back: HNSW is approximate, so the exact nearest neighbour is a recall property of the
                // graph rather than anything partitioning decides. What matters here is that every output's
                // graph can be traversed and reaches real documents.
                IndexSearcher searcher = new IndexSearcher(r);
                float[] target = VectorFor(SEGMENTS - 1, PER_SEGMENT - 1);
                int k = 10;
                TopDocs hits = searcher.Search(new KnnFloatVectorQuery("vec", target, k), k);
                AssertEquals("every output's graph should contribute", k, hits.scoreDocs.Length);
                StoredFields hitFields = searcher.StoredFields();
                foreach (ScoreDoc hit in hits.scoreDocs)
                {
                    string id = hitFields.Document(hit.doc).Get("id");
                    AssertTrue("hit on an unknown document " + id, expected.ContainsKey(id));
                    AssertTrue("hit with a non-finite score", float.IsFinite(hit.score));
                }
            }
        }
    }

    /// <summary>
    /// Every field type survives a partitioned merge, still attached to the document it came from.
    ///
    /// <p>Only doc values and the postings know about the split at all -- doc values seek to the
    /// output's range, postings are read per output -- so for every other format this asserts that
    /// being handed a reader that presents the rest of the segment as deleted is enough. Values are
    /// derived from the document's ordinal, so a value landing on the wrong document fails here rather
    /// than looking plausible.
    /// </summary>
    public virtual void TestEveryFieldTypeSurvivesPartitionedMerge()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Dictionary<string, int> expected = new Dictionary<string, int>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, Config()))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        int ord = seg * PER_SEGMENT + d;
                        w.AddDocument(EveryTypeDoc(Id(seg, d), ord));
                        expected.Put(Id(seg, d), ord);
                    }

                    w.Flush();
                }

                w.Commit();
                enabled = true;
                proceed.CountDown();
                w.MaybeMerge();
            }

            TestUtil.CheckIndex(dir);

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                AssertTrue("expected several outputs, got " + r.Leaves().Count, r.Leaves().Count > 1);
                HashSet<string> seen = new HashSet<string>();

                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    LeafReader leaf = ctx.Reader();
                    StoredFields stored = leaf.StoredFields();
                    TermVectors termVectors = leaf.TermVectors();

                    NumericDocValues num = leaf.GetNumericDocValues("num");
                    BinaryDocValues bin = leaf.GetBinaryDocValues("bin");
                    SortedSetDocValues sset = leaf.GetSortedSetDocValues("sset");
                    SortedNumericDocValues snum = leaf.GetSortedNumericDocValues("snum");
                    NumericDocValues skip = leaf.GetNumericDocValues("skip");
                    NumericDocValues norms = leaf.GetNormValues("text");
                    FloatVectorValues vecs = leaf.GetFloatVectorValues("vec");
                    ByteVectorValues bvecs = leaf.GetByteVectorValues("bvec");

                    AssertNotNull("lost doc values", num);
                    AssertNotNull("lost the skip-indexed field", skip);
                    AssertNotNull("lost norms", norms);
                    AssertNotNull("lost float vectors", vecs);
                    AssertNotNull("lost byte vectors", bvecs);
                    AssertNotNull("lost the doc-values skipper", leaf.GetDocValuesSkipper("skip"));

                    KnnVectorValues.DocIndexIterator vecIt = vecs.GetEnumerator();
                    KnnVectorValues.DocIndexIterator bvecIt = bvecs.GetEnumerator();

                    for (int doc = 0; doc < leaf.MaxDoc(); doc++)
                    {
                        string id = stored.Document(doc).Get("id");
                        AssertNotNull("document with no stored id", id);
                        AssertTrue("unknown document " + id, expected.TryGetValue(id, out int ord));
                        AssertTrue("document " + id + " appeared in two outputs", seen.Add(id));

                        AssertTrue(num.AdvanceExact(doc));
                        AssertEquals("num", ord, num.LongValue());

                        AssertTrue(bin.AdvanceExact(doc));
                        AssertEquals("bin", new BytesRef(BinFor(ord)), bin.BinaryValue());

                        AssertTrue(sset.AdvanceExact(doc));
                        AssertEquals("sset count", 2, sset.DocValueCount());
                        HashSet<string> setValues = new HashSet<string>();
                        for (int i = 0; i < 2; i++)
                        {
                            setValues.Add(sset.LookupOrd(sset.NextOrd()).Utf8ToString());
                        }

                        AssertEquals("sset", Set.Of(BinFor(ord), "shared"), setValues);

                        AssertTrue(snum.AdvanceExact(doc));
                        AssertEquals("snum count", 2, snum.DocValueCount());
                        AssertEquals("snum[0]", ord, snum.NextValue());
                        AssertEquals("snum[1]", ord + 1L, snum.NextValue());

                        AssertTrue(skip.AdvanceExact(doc));
                        AssertEquals("skip", ord, skip.LongValue());

                        AssertTrue(norms.AdvanceExact(doc));
                        AssertTrue("norm should be non-zero", norms.LongValue() > 0);

                        Terms tv = termVectors.Get(doc, "text");
                        AssertNotNull("lost term vectors for " + id, tv);
                        TermsEnum tvTerms = tv.GetEnumerator();
                        AssertTrue("term vector missing its unique term", tvTerms.SeekExact(new BytesRef("ord" + ord)));

                        AssertEquals("float vector doc", doc, vecIt.Advance(doc));
                        AssertArrayEquals("float vector", FloatVecFor(ord), vecs.VectorValue(vecIt.Index()), 0F);
                        AssertEquals("byte vector doc", doc, bvecIt.Advance(doc));
                        AssertArrayEquals("byte vector", ByteVecFor(ord), bvecs.VectorValue(bvecIt.Index()));
                    }
                }

                AssertEquals("some documents were lost", expected.KeySet(), seen);

                // The indexed structures still answer queries, across whichever output owns each document.
                IndexSearcher searcher = new IndexSearcher(r);
                foreach (int ord in new int[] { 0, 1, expected.Count / 2, expected.Count - 1 })
                {
                    AssertEquals("postings for ord" + ord, 1, searcher.Count(new TermQuery(new Term("text", "ord" + ord))));
                    AssertEquals("1d point for ord" + ord, 1, searcher.Count(IntPoint.NewExactQuery("point", ord)));
                    AssertEquals("2d point for ord" + ord, 1, searcher.Count(LongPoint.NewRangeQuery("point2d", new long[] { ord, -ord }, new long[] { ord, -ord })));
                }

                AssertEquals("shared term should match every document", expected.Count, searcher.Count(new TermQuery(new Term("text", "shared"))));
            }
        }
    }

    /// <summary>
    /// Each output is structurally identical to a segment built by indexing its documents directly.
    ///
    /// <p>The strongest statement available: rather than checking the values this test happens to
    /// think of, it duels every output against a reference segment holding the same documents in the
    /// same order, comparing terms, postings, norms, stored fields, term vectors, doc values, points
    /// and vectors. A partitioned merge is supposed to be indistinguishable from having indexed each
    /// output's share on its own, and this is that sentence as an assertion.
    /// </summary>
    public virtual void TestOutputsMatchDirectlyIndexedSegments()
    {
        // The same text is indexed twice here, so the analyzer must give identical terms each time.
        analyzer = new StandardAnalyzer();
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, Config()))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(EveryTypeDoc(Id(seg, d), seg * PER_SEGMENT + d));
                    }

                    w.Flush();
                }

                w.Commit();
                enabled = true;
                proceed.CountDown();
                w.MaybeMerge();
            }

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                AssertTrue("expected several outputs, got " + r.Leaves().Count, r.Leaves().Count > 1);
                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    LeafReader output = ctx.Reader();

                    // Rebuild exactly this output's documents, in the order it holds them.
                    StoredFields stored = output.StoredFields();
                    IList<string> ids = new List<string>();
                    for (int doc = 0; doc < output.MaxDoc(); doc++)
                    {
                        ids.Add(stored.Document(doc).Get("id"));
                    }

                    using (Lucene.Store.Directory reference = NewDirectory())
                    {
                        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
                        iwc.SetIndexSort(new Sort(new SortField("sort", SortField.Type.STRING)));
                        using (Lucene.Index.IndexWriter rw = new Lucene.Index.IndexWriter(reference, iwc))
                        {
                            foreach (string id in ids)
                            {
                                rw.AddDocument(EveryTypeDoc(id, OrdOf(id)));
                            }

                            rw.ForceMerge(1);
                        }

                        using (DirectoryReader refReader = DirectoryReader.Open(reference))
                        {
                            AssertEquals("reference should be one segment", 1, refReader.Leaves().Count);
                            AssertReaderEquals("output of a partitioned merge vs directly indexed", refReader, output);
                            // assertReaderEquals covers everything but the vectors, so compare those here.
                            AssertVectorsEqual(refReader.Leaves()[0].Reader(), output);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// A boundary landing inside a document block is refused rather than silently splitting it.
    /// </summary>
    public virtual void TestRefusesToSplitDocumentBlocks()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = MisalignedBlockConfig();
            // Serial, so the validation failure surfaces on this thread.
            iwc.SetMergeScheduler(new SerialMergeScheduler());
            Exception caught = null;
            try
            {
                using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
                {
                    // 3 does not divide the cut points the policy chooses, so a boundary lands inside a block.
                    IndexBlocks(w, 3);
                    enabled = true;
                    proceed.CountDown();
                    try
                    {
                        w.MaybeMerge();
                    }
                    catch (Exception t)
                    {
                        caught = t;
                    }

                    w.Rollback();
                }
            }
            catch (Exception t)
            {
                if (caught == null)
                {
                    caught = t;
                }
            }

            AssertNotNull("splitting a document block must be refused", caught);
            bool sawIae = false;
            for (Exception t = caught; t != null; t = t.GetCause())
            {
                if (t is ArgumentException && t.GetMessage().Contains("cuts inside a document block"))
                {
                    sawIae = true;
                    break;
                }
            }

            AssertTrue("expected a block-splitting rejection, got " + caught, sawIae);
        }
    }

    /// <summary>
    /// Blocks survive a partitioned merge when the boundaries respect them.
    ///
    /// <p>Nested documents are not excluded by the primitive; what it requires is that a cut falls
    /// between blocks. Here the block size divides the cut points, which is the same condition a
    /// policy would arrange for by aligning its boundaries to parent documents.
    /// </summary>
    public virtual void TestBlocksSurviveBoundariesThatRespectThem()
    {
        int blockSize = 4; // divides the policy's cut points (0, 40, 80, 120)
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, BlockConfig()))
            {
                IndexBlocks(w, blockSize);
                enabled = true;
                proceed.CountDown();
                w.MaybeMerge();
            }

            TestUtil.CheckIndex(dir);

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                AssertTrue("expected several outputs, got " + r.Leaves().Count, r.Leaves().Count > 1);
                foreach (LeafReaderContext ctx in r.Leaves())
                {
                    LeafReader leaf = ctx.Reader();
                    StoredFields stored = leaf.StoredFields();
                    Dictionary<string, int> perOutput = new Dictionary<string, int>();
                    for (int doc = 0; doc < leaf.MaxDoc(); doc++)
                    {
                        perOutput.Merge(stored.Document(doc).Get("parent"), 1, (a, b) => a + b);
                    }

                    foreach (KeyValuePair<string, int> e in perOutput.EntrySet())
                    {
                        AssertEquals("block " + e.Key + " was split across outputs", blockSize, e.Value);
                    }
                    // The parent of each block is still its last document, which is what block-join needs.
                    NumericDocValues parents = leaf.GetNumericDocValues("_parent");
                    AssertNotNull("lost the parent field", parents);
                    for (int doc = blockSize - 1; doc < leaf.MaxDoc(); doc += blockSize)
                    {
                        AssertTrue("document " + doc + " should be a parent", parents.AdvanceExact(doc));
                    }
                }
            }
        }
    }

    private void IndexBlocks(Lucene.Index.IndexWriter w, int blockSize)
    {
        for (int seg = 0; seg < SEGMENTS; seg++)
        {
            for (int b = 0; b < PER_SEGMENT / blockSize; b++)
            {
                IList<Lucene.Document.Document> block = new List<Lucene.Document.Document>();
                string parentId = Id(seg, b);
                for (int c = 0; c < blockSize - 1; c++)
                {
                    Lucene.Document.Document child = new Lucene.Document.Document();
                    child.Add(new StringField("kind", "child", Field.Store.NO));
                    child.Add(new StoredField("parent", parentId));
                    block.Add(child);
                }

                Lucene.Document.Document parent = new Lucene.Document.Document();
                parent.Add(new StringField("kind", "parent", Field.Store.NO));
                parent.Add(new StoredField("parent", parentId));
                parent.Add(new SortedDocValuesField("sort", new BytesRef(parentId)));
                block.Add(parent);
                w.AddDocuments(block);
            }

            w.Flush();
        }

        w.Commit();
    }

    /// <summary>
    /// Boundaries snapped to block ends, as a policy partitioning a block index must do.
    /// </summary>
    private Lucene.Index.IndexWriterConfig BlockConfig()
    {
        Lucene.Index.IndexWriterConfig iwc = MisalignedBlockConfig();
        iwc.SetMergePolicy(new BlockAlignedPartitioningMergePolicy(this));
        return iwc;
    }

    /// <summary>
    /// Boundaries on even document counts, which take no notice of blocks.
    /// </summary>
    private Lucene.Index.IndexWriterConfig MisalignedBlockConfig()
    {
        Lucene.Index.IndexWriterConfig iwc = NoAutoFlush();
        iwc.SetIndexSort(new Sort(new SortField("sort", SortField.Type.STRING)));
        iwc.SetParentField("_parent");
        iwc.SetMergePolicy(new PartitioningMergePolicy(this));
        return iwc;
    }

    /// <summary>
    /// Cuts on even document counts, then snaps each boundary forward to the end of the block it lands
    /// in -- which is what a policy partitioning a block index has to do, since a boundary is a
    /// document offset and nothing about an even split respects blocks.
    ///
    /// <p>This is also why the test cannot simply pick a block size that divides the cut points: the
    /// writer flushes on its own schedule, so segments do not all hold the same number of documents.
    /// </summary>
    private class BlockAlignedPartitioningMergePolicy(TestMultiOutputMerge pclass) : PartitioningMergePolicy(pclass)
    {
        internal override OneMerge Merge(IList<SegmentCommitInfo> segs, int[][] parts)
        {
            return new AnonymousPartitioned(pclass, segs, parts);
        }

        private sealed class AnonymousPartitioned(TestMultiOutputMerge pclass, IList<SegmentCommitInfo> segs, int[][] parts) : Partitioned(pclass, segs, parts)
        {
            public override DocRangePartitions GetDocRangePartitions(IList<CodecReader> readers)
            {
                DocRangePartitions unaligned = base.GetDocRangePartitions(readers);
                int[][] aligned = new int[readers.Count][];
                for (int i = 0; i < readers.Count; i++)
                {
                    CodecReader reader = readers[i];
                    // A parent field's numeric doc values hold a value exactly on the last document of each
                    // block, so iterating it lands on block ends.
                    NumericDocValues parents = reader.GetNumericDocValues("_parent");
                    int[] b = unaligned.Boundaries(i);
                    aligned[i] = b;
                    for (int o = 1; o < b.Length - 1; o++)
                    {
                        if (b[o] == 0 || b[o] >= reader.MaxDoc())
                        {
                            continue;
                        }

                        int blockEnd = parents.Advance(b[o] - 1);
                        b[o] = blockEnd == NumericDocValues.NO_MORE_DOCS ? reader.MaxDoc() : blockEnd + 1;
                        if (b[o] < b[o - 1])
                        {
                            b[o] = b[o - 1];
                        }
                    }
                }

                return DocRangePartitions.Of(aligned);
            }
        }
    }

    /// <summary>
    /// An index sort is not required. It is what makes an output's documents a range of keys, but the
    /// split itself is well defined without one -- the documents are distributed by position.
    /// </summary>
    public virtual void TestPartitionsAnUnsortedIndex()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
            iwc.SetMergePolicy(new PartitioningMergePolicy(this)); // deliberately no index sort
            HashSet<string> expected = new HashSet<string>();
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        w.AddDocument(Doc(Id(seg, d), 0));
                        expected.Add(Id(seg, d));
                    }

                    w.Flush();
                }

                w.Commit();
                enabled = true;
                proceed.CountDown();
                w.MaybeMerge();
            }

            TestUtil.CheckIndex(dir);

            using (DirectoryReader r = DirectoryReader.Open(dir))
            {
                AssertTrue("expected several outputs, got " + r.Leaves().Count, r.Leaves().Count > 1);
                IList<string> live = LiveIds(r);
                AssertEquals(expected.Count, live.Count);
                AssertEquals(expected, new HashSet<string>(live));
            }
        }
    }

    /// <summary>
    /// The live documents of an output are a view over the reader's own, so they must answer exactly
    /// as the bit set they replaced would have. Checked against that bit set, for {@code get} and for
    /// {@code applyMask}, which the bulk merge paths use.
    /// </summary>
    public virtual void TestRangeLiveDocsMatchesAMaterialisedBitSet()
    {
        Random random = Random();
        for (int iter = 0; iter < 200; iter++)
        {
            int maxDoc = TestUtil.NextInt(random, 1, 400);
            int a = random.NextInt(maxDoc + 1);
            int b = random.NextInt(maxDoc + 1);
            int start = Math.Min(a, b);
            int end = Math.Max(a, b);

            // No deletions, everything deleted, or a random scatter of them.
            Bits deletes;
            switch (random.NextInt(3))
            {
                case 0:
                    deletes = null;
                    break;
                case 1:
                    deletes = new Bits.MatchNoBits(maxDoc);
                    break;
                default:
                    {
                        FixedBitSet scattered = new FixedBitSet(maxDoc);
                        for (int doc = 0; doc < maxDoc; doc++)
                        {
                            if (random.NextBoolean())
                            {
                                scattered.Set(doc);
                            }
                        }

                        deletes = scattered;
                    }

                    break;
            }

            // What the reader used to build: a bit per document, masked by the deletions.
            FixedBitSet expected = new FixedBitSet(maxDoc);
            if (start < end)
            {
                expected.Set(start, end);
            }

            if (deletes != null)
            {
                deletes.ApplyMask(expected, 0);
            }

            Bits view = new DocRangeCodecReader.RangeLiveDocs(deletes, start, end, maxDoc);
            AssertEquals(maxDoc, view.Length());
            for (int doc = 0; doc < maxDoc; doc++)
            {
                AssertEquals("doc " + doc + " of [" + start + "," + end + ")", expected.Get(doc), view.Get(doc));
            }

            // applyMask over a window that stays inside the reader, since the contract reads
            // length() only up to the end of the window.
            int offset = random.NextInt(maxDoc);
            int window = TestUtil.NextInt(random, 1, maxDoc - offset);
            FixedBitSet fromView = new FixedBitSet(window);
            FixedBitSet fromBitSet = new FixedBitSet(window);
            for (int i = 0; i < window; i++)
            {
                if (random.NextBoolean())
                {
                    fromView.Set(i);
                    fromBitSet.Set(i);
                }
            }

            view.ApplyMask(fromView, offset);
            expected.ApplyMask(fromBitSet, offset);
            AssertEquals("applyMask at offset " + offset + " window " + window + " of [" + start + "," + end + ")", fromBitSet, fromView);
        }
    }

    /// <summary>
    /// A config that leaves everything written in one segment, for tests that address doc ids
    /// directly. Randomized flushing would otherwise spread the documents over several segments.
    /// </summary>
    private Lucene.Index.IndexWriterConfig OneSegmentConfig()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.SetMergePolicy(NoMergePolicy.INSTANCE);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        iwc.SetRAMBufferSizeMB(IndexWriterConfig.DEFAULT_RAM_BUFFER_SIZE_MB);
        return iwc;
    }

    /// <summary>
    /// A range reader's cursor must not walk on after being asked for a document beyond its range.
    /// {@code advanceExact} answers such a request without moving the values it wraps, so a following
    /// {@code nextDoc} would step an iterator still positioned behind the range and hand back a
    /// document a second time.
    /// </summary>
    public virtual void TestAdvanceExactPastTheRangeEndsTheIteration()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, OneSegmentConfig()))
            {
                for (int d = 0; d < PER_SEGMENT; d++)
                {
                    w.AddDocument(Doc(Id(0, d), d));
                }
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(1, reader.Leaves().Count);
                CodecReader leaf = (CodecReader)reader.Leaves()[0].Reader();
                int start = PER_SEGMENT / 4;
                int end = PER_SEGMENT / 2;
                DocRangeCodecReader ranged = new DocRangeCodecReader(leaf, start, end);
                FieldInfo field = ranged.GetFieldInfos().FieldInfo("val");

                NumericDocValues values = ranged.GetDocValuesReader().GetNumeric(field);
                AssertFalse("nothing is exposed past the range", values.AdvanceExact(end + 1));
                AssertEquals(DocValuesIterator.NO_MORE_DOCS, values.NextDoc());

                // The same reader still iterates its range correctly from a fresh cursor.
                NumericDocValues fresh = ranged.GetDocValuesReader().GetNumeric(field);
                int seen = 0;
                for (int doc = fresh.NextDoc(); doc != DocValuesIterator.NO_MORE_DOCS; doc = fresh.NextDoc())
                {
                    AssertTrue("walked outside the range at " + doc, doc >= start && doc < end);
                    seen++;
                }

                AssertEquals(end - start, seen);
            }
        }
    }

    /// <summary>
    /// An output owning no document here reads no terms dictionary and no points.
    /// </summary>
    public virtual void TestEmptyRangeReadsNothing()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, OneSegmentConfig()))
            {
                for (int d = 0; d < PER_SEGMENT; d++)
                {
                    w.AddDocument(Doc(Id(0, d), d));
                }
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(1, reader.Leaves().Count);
                CodecReader leaf = (CodecReader)reader.Leaves()[0].Reader();
                DocRangeCodecReader empty = new DocRangeCodecReader(leaf, 7, 7);
                AssertEquals(0, empty.NumDocs());
                AssertNull(empty.GetPostingsReader());
                AssertNull(empty.GetPointsReader());
                AssertFalse(empty.GetLiveDocs().Get(7));

                DocRangeCodecReader occupied = new DocRangeCodecReader(leaf, 7, 8);
                AssertNotNull(occupied.GetPostingsReader());
                AssertTrue(occupied.GetLiveDocs().Get(7));
                AssertFalse(occupied.GetLiveDocs().Get(8));
            }
        }
    }

    /// <summary>
    /// What the whole point of an index sort is: boundaries placed where the key changes, rather than
    /// on document counts, give outputs that each own a disjoint range of that key.
    ///
    /// <p>The boundaries are offsets into the inputs as they stand before the merge, but each input is
    /// already sorted, so a contiguous range of an input is a range of keys within it. Taking the same
    /// key in every input therefore gives one output the whole of that key range, and the merge sorts
    /// it as usual.
    /// </summary>
    public virtual void TestBoundariesOnAKeyGiveDisjointKeyRanges()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
            iwc.SetIndexSort(new Sort(new SortField("tenant", SortField.Type.STRING)));
            iwc.SetMergePolicy(new KeyPartitioningMergePolicy());
            Random random = Random();
            int expected = 0;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        Lucene.Document.Document doc = Doc(Id(seg, d), 0);
                        // Tenants land in every segment, so no input holds a key range of its own.
                        doc.Add(new SortedDocValuesField("tenant", new BytesRef(Tenant(random.NextInt(10)))));
                        w.AddDocument(doc);
                        expected++;
                    }

                    w.Commit();
                }

                w.ForceMerge(OUTPUTS, true);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(OUTPUTS, reader.Leaves().Count);
                AssertEquals(expected, reader.NumDocs());
                string previousMax = null;
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    SortedDocValues tenants = ctx.Reader().GetSortedDocValues("tenant");
                    string min = null;
                    string max = null;
                    for (int doc = 0; doc < ctx.Reader().MaxDoc(); doc++)
                    {
                        AssertTrue(tenants.AdvanceExact(doc));
                        string value = tenants.LookupOrd(tenants.OrdValue()).Utf8ToString();
                        if (min == null)
                        {
                            min = value;
                        }

                        AssertTrue("segment is not sorted at doc " + doc, max == null || value.CompareTo(max) >= 0);
                        max = value;
                    }

                    AssertNotNull("an output holds no documents", min);
                    if (previousMax != null)
                    {
                        AssertTrue("key ranges overlap: " + previousMax + " then " + min, min.CompareTo(previousMax) > 0);
                    }

                    previousMax = max;
                }
            }
        }
    }

    /// <summary>
    /// Same as {@link #testBoundariesOnAKeyGiveDisjointKeyRanges}, but the sort puts missing values
    /// last. A range-restricted input hides the sort values of the documents outside its range, so
    /// they compare as missing; sorting them last made every later input look like it started with the
    /// largest possible key, which let {@link MultiSorter} conclude the inputs were already in order
    /// and concatenate them instead of merge-sorting.
    /// </summary>
    public virtual void TestBoundariesOnAKeyWithMissingLastSort()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
            iwc.SetIndexSort(new Sort(new SortField("tenant", SortField.Type.STRING, false, SortField.STRING_LAST)));
            iwc.SetMergePolicy(new KeyPartitioningMergePolicy());
            Random random = Random();
            int expected = 0;
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int seg = 0; seg < SEGMENTS; seg++)
                {
                    for (int d = 0; d < PER_SEGMENT; d++)
                    {
                        Lucene.Document.Document doc = Doc(Id(seg, d), 0);
                        doc.Add(new SortedDocValuesField("tenant", new BytesRef(Tenant(random.NextInt(10)))));
                        w.AddDocument(doc);
                        expected++;
                    }

                    w.Commit();
                }

                w.ForceMerge(OUTPUTS, true);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(OUTPUTS, reader.Leaves().Count);
                AssertEquals(expected, reader.NumDocs());
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    SortedDocValues tenants = ctx.Reader().GetSortedDocValues("tenant");
                    string max = null;
                    for (int doc = 0; doc < ctx.Reader().MaxDoc(); doc++)
                    {
                        AssertTrue(tenants.AdvanceExact(doc));
                        string value = tenants.LookupOrd(tenants.OrdValue()).Utf8ToString();
                        AssertTrue("segment is not sorted at doc " + doc, max == null || value.CompareTo(max) >= 0);
                        max = value;
                    }
                }
            }
        }
    }

    private static string Tenant(int i)
    {
        return String.Format(Locale.ROOT, "tenant-{0:D2}", i);
    }

    /// <summary>
    /// Cuts each input where the tenant reaches a boundary value, which is what a policy partitioning
    /// by key does. The offsets differ per input, since each holds its own mix of tenants.
    /// </summary>
    private class KeyPartitioningMergePolicy : MergePolicy
    {
        private readonly string[] cuts = new string[] { Tenant(3), Tenant(7) };

        public override MergeSpecification FindForcedMerges(SegmentInfos infos, int max, IDictionary<SegmentCommitInfo, bool> toMerge, MergeContext ctx)
        {
            IList<SegmentCommitInfo> segs = new List<SegmentCommitInfo>();
            foreach (SegmentCommitInfo si in infos)
            {
                if (ctx.GetMergingSegments().Contains(si))
                {
                    return null;
                }

                if (toMerge.ContainsKey(si))
                {
                    segs.Add(si);
                }
            }
            // Splitting leaves as many segments as it found outputs, so answering again would replan
            // the merge for ever.
            if (segs.Count <= max)
            {
                return null;
            }

            MergeSpecification spec = new MergeSpecification();
            spec.Add(new AnonymousMergePolicy2(this, segs));
            return spec;
        }

        private sealed class AnonymousMergePolicy2(KeyPartitioningMergePolicy pclass, IList<SegmentCommitInfo> segs) : MergePolicy.OneMerge(segs)
        {
            public override bool IsPartitioned()
            {
                return true;
            }

            public override DocRangePartitions GetDocRangePartitions(IList<CodecReader> readers)
            {
                int[][] boundaries = new int[readers.Count][];

                for (int row = 0; row < boundaries.Length; row++)
                {
                    boundaries[row] = new int[pclass.cuts.Length + 2];
                }

                for (int i = 0; i < readers.Count; i++)
                {
                    CodecReader reader = readers[i];
                    SortedDocValues tenants = reader.GetSortedDocValues("tenant");
                    int next = 1;
                    for (int doc = 0; doc < reader.MaxDoc() && next <= pclass.cuts.Length; doc++)
                    {
                        AssertTrue(tenants.AdvanceExact(doc));
                        string value = tenants.LookupOrd(tenants.OrdValue()).Utf8ToString();
                        while (next <= pclass.cuts.Length && value.CompareTo(pclass.cuts[next - 1]) >= 0)
                        {
                            boundaries[i][next++] = doc;
                        }
                    }
                    while (next <= pclass.cuts.Length)
                    {
                        boundaries[i][next++] = reader.MaxDoc();
                    }

                    boundaries[i][pclass.cuts.Length + 1] = reader.MaxDoc();
                }

                return DocRangePartitions.Of(boundaries);
            }
        }

        public override MergeSpecification FindMerges(MergeTrigger? t, SegmentInfos infos, MergeContext ctx)
        {
            return null;
        }

        public override MergeSpecification FindForcedDeletesMerges(SegmentInfos i, MergeContext c)
        {
            return null;
        }
    }

    private class PartitioningMergePolicy(TestMultiOutputMerge pclass) : MergePolicy
    {
        /// <summary>
        /// Overridden by the block-aware subclass, which needs to adjust the boundaries.
        /// </summary>
        internal virtual OneMerge Merge(IList<SegmentCommitInfo> segs, int[][] parts)
        {
            return new Partitioned(pclass, segs, parts);
        }

        public override MergeSpecification FindMerges(MergeTrigger? t, SegmentInfos infos, MergeContext ctx)
        {
            if (pclass.enabled == false || infos.Size() < 2)
            {
                return null;
            }

            IList<SegmentCommitInfo> segs = new List<SegmentCommitInfo>();
            foreach (SegmentCommitInfo si in infos)
            {
                if (ctx.GetMergingSegments().Contains(si))
                {
                    return null;
                }

                segs.Add(si);
            }

            int[][] parts = new int[segs.Count][];
            for (int i = 0; i < segs.Count; i++)
            {
                int maxDoc = segs[i].info.MaxDoc();
                int[] b = new int[OUTPUTS + 1];
                for (int o = 0; o <= OUTPUTS; o++)
                {
                    b[o] = (int)((long)o * maxDoc / OUTPUTS);
                }

                parts[i] = b;
            }

            MergeSpecification spec = new MergeSpecification();
            spec.Add(Merge(segs, parts));
            // One partitioned merge per test, and then done. This policy has no fixed point -- it
            // answers every request while there is more than one segment, and it turns OUTPUTS
            // segments back into OUTPUTS segments -- while IndexWriter asks the policy again after
            // every merge it finishes. Under the concurrent scheduler the writer closes out from
            // under that; under the serial one, which the framework picks at random, the scheduler
            // drains the queue in a loop and the merges never stop.
            pclass.enabled = false;
            return spec;
        }

        public override MergeSpecification FindForcedMerges(SegmentInfos i, int m, IDictionary<SegmentCommitInfo, bool> s, MergeContext c)
        {
            return null;
        }

        public override MergeSpecification FindForcedDeletesMerges(SegmentInfos i, MergeContext c)
        {
            return null;
        }
    }

    /// <summary>
    /// Emits boundaries that do not cover every document.
    /// </summary>
    private class BadPartitioningMergePolicy(TestMultiOutputMerge pclass) : PartitioningMergePolicy(pclass)
    {
        public override MergeSpecification FindMerges(MergeTrigger? t, SegmentInfos infos, MergeContext ctx)
        {
            MergeSpecification spec = base.FindMerges(t, infos, ctx);
            if (spec == null)
            {
                return null;
            }

            MergeSpecification bad = new MergeSpecification();
            foreach (OneMerge m in spec.merges)
            {
                int[][] parts = ((Partitioned)m).parts;
                parts[0][parts[0].Length - 1] -= 1; // last boundary no longer maxDoc
                bad.Add(new Partitioned(pclass, m.segments, parts));
            }

            return bad;
        }
    }

    private class Partitioned : MergePolicy.OneMerge
    {
        internal readonly int[][] parts;

        private readonly TestMultiOutputMerge pclass;

        internal Partitioned(TestMultiOutputMerge pclass, IList<SegmentCommitInfo> segments, int[][] parts) : base(segments)
        {
            this.pclass = pclass;
            this.parts = parts;
        }

        public override bool IsPartitioned()
        {
            return true;
        }

        public override DocRangePartitions GetDocRangePartitions(IList<CodecReader> readers)
        {
            return DocRangePartitions.Of(parts);
        }

        public override CodecReader WrapForMerge(CodecReader reader)
        {
            // Runs after initMergeReaders has snapshotted liveDocs, so anything the
            // test deletes from here on is genuinely concurrent.
            pclass.mergeStarted.CountDown();
            try
            {
                pclass.proceed.Await(30, TimeUnit.SECONDS);
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                Thread.CurrentThread.Interrupt();
                throw new System.IO.IOException(e.Message, e);
            }

            return reader;
        }
    }
}
