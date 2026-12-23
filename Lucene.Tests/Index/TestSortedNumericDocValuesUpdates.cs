using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using static Lucene.Document.Field;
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
/// Tests in-place updates of SORTED_NUMERIC doc-values. An update sets a single value per matched
/// document, replacing whatever value(s) that document had; the field itself may be single- or
/// multi-valued, and documents not matched by the update keep their existing values. A single-valued
/// column is stored as a numeric column and reuses the numeric update machinery; a multi-valued
/// column is preserved and merged per-doc.
/// </summary>
public class TestSortedNumericDocValuesUpdates : LuceneTestCase
{
    private Lucene.Document.Document Doc(int id, params long[] values)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "doc-" + id, Field.Store.NO));
        foreach (long v in values)
        {
            doc.Add(new SortedNumericDocValuesField("val", v));
        }

        return doc;
    }

    private Lucene.Index.IndexWriterConfig Conf()
    {
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // exercise both the classic dense rewrite and the sparse-delta overlay
        conf.SetMaxDocValuesOverlays(Random().NextBoolean() ? 0 : 1 + Random().NextInt(4));
        return conf;
    }

    public virtual void TestSimpleReplace()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, Conf());
        writer.AddDocument(Doc(0, 3));
        writer.AddDocument(Doc(1, 5));
        writer.Commit();

        writer.UpdateSortedNumericDocValue(new Term("id", "doc-0"), "val", 9);
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            IDictionary<string, long[]> values = Collect(reader);
            AssertArrayEquals(new long[] { 9 }, values["doc-0"]);
            AssertArrayEquals(new long[] { 5 }, values["doc-1"]);
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestUpdateViaFieldsApi()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, Conf());
        writer.AddDocument(Doc(0, 1));
        writer.Commit();

        writer.UpdateDocValues(new Term("id", "doc-0"), new SortedNumericDocValuesField("val", 42));
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertArrayEquals(new long[] { 42 }, Collect(reader)["doc-0"]);
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestMultipleFieldsSameNameLastWins()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, Conf());
        writer.AddDocument(Doc(0, 1));
        writer.Commit();
        // two same-named single-valued sorted-numeric fields in one update behave like numeric updates:
        // each is applied and the last one wins (this is not a multi-valued update).
        writer.UpdateDocValues(new Term("id", "doc-0"), new SortedNumericDocValuesField("val", 1), new SortedNumericDocValuesField("val", 2));
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertArrayEquals(new long[] { 2 }, Collect(reader)["doc-0"]);
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestUpdateOverMultiValuedBase()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, Conf());
        writer.AddDocument(Doc(0, 1, 2, 3)); // genuinely multi-valued base
        writer.AddDocument(Doc(1, 7, 8));
        writer.Commit();

        // updating doc-0 to a single value succeeds even though the column is multi-valued; doc-1 keeps
        // its whole value set.
        writer.UpdateSortedNumericDocValue(new Term("id", "doc-0"), "val", 99);
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            IDictionary<string, long[]> values = Collect(reader);
            AssertArrayEquals(new long[] { 99 }, values["doc-0"]);
            AssertArrayEquals(new long[] { 7, 8 }, values["doc-1"]);
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestUpdateKeepsOtherDocsMultiValuedAcrossMerge()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = Conf();
        conf.SetMaxBufferedDocs(2);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        for (int i = 0; i < 6; i++)
        {
            writer.AddDocument(Doc(i, i * 10L, i * 10L + 1, i * 10L + 2)); // 3 values each
            if (i % 2 == 1)
            {
                writer.Commit();
            }
        }
        // update a few docs to a single value; the rest must keep their 3-value sets, through a merge.
        writer.UpdateSortedNumericDocValue(new Term("id", "doc-1"), "val", 500);
        writer.UpdateSortedNumericDocValue(new Term("id", "doc-4"), "val", 501);
        writer.ForceMerge(1);
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            IDictionary<string, long[]> values = Collect(reader);
            for (int i = 0; i < 6; i++)
            {
                if (i == 1)
                {
                    AssertArrayEquals(new long[] { 500 }, values["doc-1"]);
                }
                else if (i == 4)
                {
                    AssertArrayEquals(new long[] { 501 }, values["doc-4"]);
                }
                else
                {
                    AssertArrayEquals(new long[] { i * 10L, i * 10L + 1, i * 10L + 2 }, values["doc-" + i]);
                }
            }
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestDenseRewriteOverMultiValuedBase()
    {
        // maxDocValuesOverlays == 0 forces a dense full-column rewrite on every update. With a
        // multi-valued base the rewrite merges the base column with the single-valued update per doc
        // (the update winning): the matched doc collapses to the single update value while every other
        // doc keeps its whole (sorted) value set read from the base column.
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxDocValuesOverlays(0)))
        {
            w.AddDocument(Doc(0, 5, 1, 3)); // multi-valued, unsorted input
            w.AddDocument(Doc(1, 9, 8));
            w.AddDocument(Doc(2, 2)); // single-valued
            w.Commit();

            w.UpdateSortedNumericDocValue(new Term("id", "doc-1"), "val", 42);
            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                IDictionary<string, long[]> values = Collect(reader);
                AssertArrayEquals(new long[] { 1, 3, 5 }, values["doc-0"]); // untouched, sorted
                AssertArrayEquals(new long[] { 42 }, values["doc-1"]); // replaced with a single value
                AssertArrayEquals(new long[] { 2 }, values["doc-2"]); // untouched
            }
            // overlays are disabled, so the update produced a dense column, not a sparse delta.
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            AssertTrue(sis.Info(0).GetDocValuesOverlays().IsEmpty());
            TestUtil.CheckIndex(dir);
        }
    }

    public virtual void TestFoldToDenseOverMultiValuedBase()
    {
        // Drive a fold-to-dense rewrite over a genuinely multi-valued base. With
        // maxDocValuesOverlays==1
        // the first round writes a sparse delta; once its coverage crosses
        // FOLD_TO_DENSE_COVERAGE_RATIO (0.5) the next update folds the field back to a single dense
        // column, merging the single-valued update over the multi-valued base per doc. Docs never
        // updated
        // must keep their full value sets.
        int numDocs = 10;
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxDocValuesOverlays(1).SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            for (int i = 0; i < numDocs; i++)
            {
                w.AddDocument(Doc(i, i, i + 100)); // two values each; sorted view is {i, i+100}
            }

            w.Commit();

            // Round 1: update 7 of 10 docs (> 50% coverage) so the delta will trigger a fold on the next
            // write. Docs 7, 8, 9 are never touched and stay multi-valued in the base.
            Dictionary<string, long[]> expected = new Dictionary<string, long[]>();
            for (int i = 0; i < numDocs; i++)
            {
                expected.Put("doc-" + i, new long[] { i, i + 100L });
            }

            for (int i = 0; i <= 6; i++)
            {
                w.UpdateSortedNumericDocValue(new Term("id", "doc-" + i), "val", 1000L + i);
                expected.Put("doc-" + i, new long[] { 1000L + i });
            }

            w.Commit();

            // Round 2: a single further update now folds to a dense column over the multi-valued base.
            w.UpdateSortedNumericDocValue(new Term("id", "doc-0"), "val", 2000L);
            expected.Put("doc-0", new long[] { 2000L });
            w.Commit();

            // The fold collapses the field back to one dense column, clearing the sparse overlay.
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            AssertEquals(1, sis.Size());
            AssertTrue("fold-to-dense should have cleared the overlay", sis.Info(0).GetDocValuesOverlays().IsEmpty());

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IDictionary<string, long[]> values = Collect(reader);
                foreach (KeyValuePair<string, long[]> e in expected.EntrySet())
                {
                    AssertArrayEquals(e.Key, e.Value, values[e.Key]);
                }
            }

            TestUtil.CheckIndex(dir);
        }
    }

    public virtual void TestUpdateThenDelete()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, Conf());
        writer.AddDocument(Doc(0, 1));
        writer.AddDocument(Doc(1, 3));
        writer.Commit();

        writer.UpdateSortedNumericDocValue(new Term("id", "doc-0"), "val", 100);
        writer.DeleteDocuments(new Term("id", "doc-1"));
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            IDictionary<string, long[]> values = Collect(reader);
            AssertArrayEquals(new long[] { 100 }, values["doc-0"]);
            AssertFalse(values.ContainsKey("doc-1"));
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestNRTReopenSeesUpdates()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, Conf());
        writer.AddDocument(Doc(0, 1));
        using (DirectoryReader r1 = DirectoryReader.Open(writer))
        {
            AssertArrayEquals(new long[] { 1 }, Collect(r1)["doc-0"]);
            writer.UpdateSortedNumericDocValue(new Term("id", "doc-0"), "val", 8);
            using (DirectoryReader r2 = DirectoryReader.OpenIfChanged(r1))
            {
                AssertNotNull(r2);
                AssertArrayEquals(new long[] { 8 }, Collect(r2)["doc-0"]);
            }
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestStackedUpdatesNewestWins()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = Conf();
        conf.SetMaxDocValuesOverlays(4); // force the overlay path with several stacked deltas
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        writer.AddDocument(Doc(0, 1));
        writer.AddDocument(Doc(1, 2));
        writer.Commit();
        for (int gen = 0; gen < 5; gen++)
        {
            writer.UpdateSortedNumericDocValue(new Term("id", "doc-0"), "val", gen * 10L);
            writer.Commit();
        }

        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertArrayEquals(new long[] { 40 }, Collect(reader)["doc-0"]);
            AssertArrayEquals(new long[] { 2 }, Collect(reader)["doc-1"]);
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestAcrossSegmentsAndMerge()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = Conf();
        conf.SetMaxBufferedDocs(2);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        for (int i = 0; i < 10; i++)
        {
            writer.AddDocument(Doc(i, i));
            if (i % 2 == 1)
            {
                writer.Commit();
            }
        }

        for (int i = 0; i < 10; i++)
        {
            writer.UpdateSortedNumericDocValue(new Term("id", "doc-" + i), "val", i * 100L);
        }

        writer.ForceMerge(1);
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            IDictionary<string, long[]> values = Collect(reader);
            for (int i = 0; i < 10; i++)
            {
                AssertArrayEquals("doc-" + i, new long[] { i * 100L }, values["doc-" + i]);
            }
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestRejectWrongType()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, Conf());
        writer.AddDocument(Doc(0, 1));
        writer.Commit();
        // "val" is SORTED_NUMERIC; trying to update it as NUMERIC must fail
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => writer.UpdateNumericDocValue(new Term("id", "doc-0"), "val", 5L));
        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestRejectIndexSortField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = Conf();
        conf.SetIndexSort(new Sort(new SortedNumericSortField("val", SortField.Type.LONG)));
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        writer.AddDocument(Doc(0, 1));
        writer.Commit();
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => writer.UpdateSortedNumericDocValue(new Term("id", "doc-0"), "val", 5L));
        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestFoldsToDenseOnFullCorpusUpdates()
    {
        // Mirrors TestIncrementalDocValuesUpdates#testFoldsToDenseOnFullCorpusUpdates for the
        // single-valued sorted-numeric column, which reuses the numeric overlay/fold machinery: once
        // the
        // stacked deltas cover the whole corpus the field folds back to a single dense column.
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxDocValuesOverlays(2)))
        {
            int numDocs = 40;
            for (int i = 0; i < numDocs; i++)
            {
                w.AddDocument(Doc(i, i));
            }

            long expected = 0;
            for (int round = 0; round < 12; round++)
            {
                expected = 1000L + round;
                for (int i = 0; i < numDocs; i++)
                {
                    w.UpdateSortedNumericDocValue(new Term("id", "doc-" + i), "val", expected + i);
                }

                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                IDictionary<string, long[]> values = Collect(reader);
                for (int i = 0; i < numDocs; i++)
                {
                    AssertArrayEquals(new long[] { expected + i }, values["doc-" + i]);
                }
            }

            TestUtil.CheckIndex(dir);
        }
    }

    public virtual void TestSparseFoldOverDenseBase()
    {
        // Mirrors TestIncrementalDocValuesUpdates#testSparseFoldOverDenseBase: after a fold-to-dense
        // the
        // field's base becomes a dense generation (!= -1), and further updates must keep stacking a
        // sparse overlay over that dense base rather than clearing it. The singleton wrap/unwrap of the
        // sorted-numeric fold must preserve this.
        int numDocs = 10;
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMaxDocValuesOverlays(1).SetMergePolicy(NoMergePolicy.INSTANCE)))
        {
            for (int i = 0; i < numDocs; i++)
            {
                w.AddDocument(Doc(i, i));
            }

            w.Commit();
            // Update every doc twice: the second round's coverage reaches maxDoc and folds to a dense
            // column, so the field's base becomes a dense generation rather than the core column.
            for (int round = 1; round <= 2; round++)
            {
                for (int i = 0; i < numDocs; i++)
                {
                    w.UpdateSortedNumericDocValue(new Term("id", "doc-" + i), "val", 100L * round + i);
                }

                w.Commit();
            }
            // Now keep updating a single doc across two more folds over the dense base.
            for (int round = 0; round < 2; round++)
            {
                w.UpdateSortedNumericDocValue(new Term("id", "doc-0"), "val", 999L + round);
                w.Commit();
            }
            // The last fold over the dense base must stay sparse: an overlay whose base is a dense
            // generation (!= -1) with a folded delta, not a full-column rewrite that clears the overlay.
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            AssertEquals(1, sis.Size());
            IDictionary<int, long[]> overlays = sis.Info(0).GetDocValuesOverlays();
            AssertFalse("expected a sparse overlay over the dense base", overlays.IsEmpty());
            long[] packed = overlays.Values().GetEnumerator().Next();
            AssertTrue("base should be a dense generation, not the core column", packed[0] != -1);
            AssertTrue("expected at least one delta over the dense base", packed.Length >= 2);
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IDictionary<string, long[]> values = Collect(reader);
                AssertArrayEquals(new long[] { 1000L }, values["doc-0"]);
                for (int i = 1; i < numDocs; i++)
                {
                    AssertArrayEquals(new long[] { 200L + i }, values["doc-" + i]);
                }
            }

            TestUtil.CheckIndex(dir);
        }
    }

    public virtual void TestRandom()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, Conf());
        int numDocs = AtLeast(50);
        Dictionary<string, long[]> expected = new Dictionary<string, long[]>();
        for (int i = 0; i < numDocs; i++)
        {
            // start single-valued so every doc can be updated in place
            long v = Random().NextInt(1000);
            writer.AddDocument(Doc(i, v));
            expected.Put("doc-" + i, new long[] { v });
            if (Rarely())
            {
                writer.Commit();
            }
        }

        int numUpdates = AtLeast(100);
        for (int u = 0; u < numUpdates; u++)
        {
            int id = Random().NextInt(numDocs);
            long v = Random().NextInt(1000);
            writer.UpdateSortedNumericDocValue(new Term("id", "doc-" + id), "val", v);
            expected.Put("doc-" + id, new long[] { v });
            if (Rarely())
            {
                writer.Commit();
            }

            if (Rarely())
            {
                writer.ForceMerge(1 + Random().NextInt(3));
            }
        }

        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            IDictionary<string, long[]> actual = Collect(reader);
            foreach (KeyValuePair<string, long[]> e in expected.EntrySet())
            {
                AssertArrayEquals(e.Key, e.Value, actual[e.Key]);
            }
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestRandomMultiValued()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        // Low overlay budget (0..2) so stacked deltas frequently fold to a dense rewrite over the
        // multi-valued base, exercising the base+update dense merge against the model.
        conf.SetMaxDocValuesOverlays(Random().NextInt(3));
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        int numDocs = AtLeast(50);
        Dictionary<string, long[]> expected = new Dictionary<string, long[]>();
        for (int i = 0; i < numDocs; i++)
        {
            // Seed genuinely multi-valued docs (1..4 values). Many docs are never updated below, so they
            // keep their multi-valued sets and force the dense rewrites to read a multi-valued base.
            long[] vals = new long[1 + Random().NextInt(4)];
            for (int j = 0; j < vals.Length; j++)
            {
                vals[j] = Random().NextInt(1000);
            }

            writer.AddDocument(Doc(i, vals));
            long[] sorted = (long[])vals.Clone();
            DummyArrays.Sort(sorted); // a sorted-numeric column returns its values ascending, keeping dups
            expected.Put("doc-" + i, sorted);
            if (Rarely())
            {
                writer.Commit();
            }
        }

        int numUpdates = AtLeast(100);
        for (int u = 0; u < numUpdates; u++)
        {
            // Only update a subset of docs so a good fraction stay multi-valued in the base.
            int id = Random().NextInt(numDocs);
            long v = Random().NextInt(1000);
            writer.UpdateSortedNumericDocValue(new Term("id", "doc-" + id), "val", v);
            expected.Put("doc-" + id, new long[] { v }); // an update replaces the whole set with one value
            if (Rarely())
            {
                writer.Commit();
            }

            if (Rarely())
            {
                writer.ForceMerge(1 + Random().NextInt(3));
            }
        }

        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            IDictionary<string, long[]> actual = Collect(reader);
            foreach (KeyValuePair<string, long[]> e in expected.EntrySet())
            {
                AssertArrayEquals(e.Key, e.Value, actual[e.Key]);
            }
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestMixedSingleAndMultiValuedSegments()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, Conf());

        // Alternate segments: even segments hold only single-valued "val" docs (a singleton column on
        // disk), odd segments hold multi-valued "val" docs (a true sorted-numeric column). Every doc
        // also has an always-single-valued "sv" field. Merging then combines singleton and
        // non-singleton columns for "val", while "sv" stays single-valued everywhere.
        int numSegments = 6;
        int docsPerSegment = 5;
        Dictionary<string, long[]> expectedVal = new Dictionary<string, long[]>();
        Dictionary<string, long[]> expectedSv = new Dictionary<string, long[]>();
        int id = 0;
        for (int s = 0; s < numSegments; s++)
        {
            bool multiValued = (s % 2 == 1);
            for (int d = 0; d < docsPerSegment; d++, id++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new StringField("id", "doc-" + id, Field.Store.NO));
                long sv = id * 7L;
                doc.Add(new SortedNumericDocValuesField("sv", sv));
                expectedSv.Put("doc-" + id, new long[] { sv });
                long[] vals = multiValued ? new long[] { id, id + 1000L } : new long[] { id };
                foreach (long v in vals)
                {
                    doc.Add(new SortedNumericDocValuesField("val", v));
                }

                long[] sorted = (long[])vals.Clone();
                DummyArrays.Sort(sorted);
                expectedVal.Put("doc-" + id, sorted);
                writer.AddDocument(doc);
            }

            writer.Commit(); // one segment per iteration
        }

        int totalDocs = id;

        // Update every third doc's "val" (a single-valued update: collapses a multi-valued doc, or just
        // changes a single-valued one) and its "sv" (which stays single-valued).
        for (int u = 0; u < totalDocs; u += 3)
        {
            writer.UpdateSortedNumericDocValue(new Term("id", "doc-" + u), "val", 5000L + u);
            expectedVal.Put("doc-" + u, new long[] { 5000L + u });
            writer.UpdateSortedNumericDocValue(new Term("id", "doc-" + u), "sv", 9000L + u);
            expectedSv.Put("doc-" + u, new long[] { 9000L + u });
        }

        writer.ForceMerge(1);

        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(1, reader.Leaves().Count);
            LeafReader leaf = reader.Leaves()[0].Reader();
            // "val" mixes multi-valued docs from the odd segments, so its merged column is not a
            // singleton.
            AssertFalse("val column should be multi-valued", DocValues.IsSingleton(leaf.GetSortedNumericDocValues("val")));
            // "sv" was single-valued on every doc and only ever updated with a single value, so its
            // merged column must be a singleton.
            AssertTrue("sv column should be a singleton", DocValues.IsSingleton(leaf.GetSortedNumericDocValues("sv")));

            IDictionary<string, long[]> actualVal = Collect(reader, "val");
            IDictionary<string, long[]> actualSv = Collect(reader, "sv");
            for (int i = 0; i < totalDocs; i++)
            {
                string key = "doc-" + i;
                AssertArrayEquals(key + " val", expectedVal.GetValueOrDefault(key), actualVal[key]);
                AssertArrayEquals(key + " sv", expectedSv.GetValueOrDefault(key), actualSv[key]);
            }
        }

        writer.Commit(); // persist the merged segment + updates so checkIndex validates them
        TestUtil.CheckIndex(dir);
        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestUpdateAllToSingleValueBecomesSingletonAfterMerge()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // Overlays on, so the single-valued updates are written as sparse deltas over the multi-valued
        // base rather than as a dense rewrite.
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxDocValuesOverlays(1 + Random().NextInt(4));
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        int numDocs = 20;
        for (int i = 0; i < numDocs; i++)
        {
            writer.AddDocument(Doc(i, i, i + 100L, i + 200L)); // 3 values each -> multi-valued column
        }

        writer.Commit();

        // Update every doc to a single value.
        Dictionary<string, long[]> expected = new Dictionary<string, long[]>();
        for (int i = 0; i < numDocs; i++)
        {
            writer.UpdateSortedNumericDocValue(new Term("id", "doc-" + i), "val", 1000L + i);
            expected.Put("doc-" + i, new long[] { 1000L + i });
        }

        // Add one more (single-valued) doc in its own segment: this guarantees at least two segments,
        // so forceMerge(1) actually runs a merge (a forceMerge of a single segment is a no-op and would
        // leave the sparse overlay in place, which reports non-singleton because its base layer is
        // multi-valued). The merge materializes everything into one dense column; every doc now holds a
        // single value, so the codec stores it without an addresses table and it reads back as a
        // singleton.
        writer.AddDocument(Doc(numDocs, 5000L));
        expected.Put("doc-" + numDocs, new long[] { 5000L });
        writer.Commit();
        writer.ForceMerge(1);

        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(1, reader.Leaves().Count);
            LeafReader leaf = reader.Leaves()[0].Reader();
            AssertTrue("a merged column whose every doc holds a single value should be a singleton", DocValues.IsSingleton(leaf.GetSortedNumericDocValues("val")));
            IDictionary<string, long[]> actual = Collect(reader);
            for (int i = 0; i <= numDocs; i++)
            {
                AssertArrayEquals("doc-" + i, expected.GetValueOrDefault("doc-" + i), actual["doc-" + i]);
            }
        }

        writer.Commit();
        TestUtil.CheckIndex(dir);
        IOUtils.Dispose(writer, dir);
    }

    /// <summary>
    /// advanceExact on the doc the iterator is already on must read the doc's values again from the
    /// first one. An update over a multi-valued column is written as a delta overlay on the base
    /// column, so the values of a doc that was not updated come from the multi-valued base.
    /// </summary>
    public virtual void TestAdvanceExactSameDocOverMultiValuedBase()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMaxDocValuesOverlays(1 + Random().NextInt(4)); // write the update as a delta overlay
        conf.SetMergePolicy(NoMergePolicy.INSTANCE); // a merge would fold the overlay away
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        Dictionary<string, long[]> expected = new Dictionary<string, long[]>();
        for (int i = 0; i < 10; i++)
        {
            writer.AddDocument(Doc(i, 100 + i, 200 + i, 300 + i));
            expected.Put("doc-" + i, new long[] { 100 + i, 200 + i, 300 + i });
        }

        writer.Commit();
        writer.UpdateSortedNumericDocValue(new Term("id", "doc-5"), "val", 7);
        expected.Put("doc-5", new long[] { 7 });
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            bool overlaid = false;
            foreach (LeafReaderContext ctx in reader.Leaves())
            {
                overlaid |= ctx.Reader().GetSortedNumericDocValues("val") is OverlaySortedNumericDocValues;
            }

            AssertTrue("the update should be read through an overlay", overlaid);
            AssertReadsSameDocAgain(reader, expected);
        }

        IOUtils.Dispose(writer, dir);
    }

    /// <summary>
    /// Sorting by a multi-valued field reads each doc that can enter the full queue twice: once to
    /// compare it with the bottom of the queue and once more to copy it into the queue. Both reads
    /// must see the doc's values, also after updates were layered over the multi-valued column.
    /// </summary>
    public virtual void TestSortOnMultiValuedFieldAfterUpdate()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMaxDocValuesOverlays(1 + Random().NextInt(4)); // write the updates as delta overlays
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        int numDocs = AtLeast(20);
        Dictionary<string, long[]> expected = new Dictionary<string, long[]>();
        for (int i = 0; i < numDocs; i++)
        {
            writer.AddDocument(Doc(i, 1000 + i, 2000 + i));
            expected.Put("doc-" + i, new long[] { 1000 + i, 2000 + i });
        }

        writer.Commit();
        // Update a few docs to a single value below or above every other value. All sort values stay
        // distinct, so the expected top hits are unambiguous.
        for (int i = 0; i < numDocs; i++)
        {
            if (i == 0 || Random().NextInt(4) == 0)
            {
                long value = Random().NextBoolean() ? i : 3000 + i;
                writer.UpdateSortedNumericDocValue(new Term("id", "doc-" + i), "val", value);
                expected.Put("doc-" + i, new long[] { value });
            }
        }

        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            IndexSearcher searcher = NewSearcher(reader);
            foreach (SortedNumericSelector.Type selector in Enum.GetValues<SortedNumericSelector.Type>())
            {
                foreach (bool reverse in new bool[] { false, true })
                {
                    IList<long> selected = new List<long>();
                    foreach (long[] values in expected.Values())
                    {
                        selected.Add(selector == SortedNumericSelector.Type.MIN ? values[0] : values[values.Length - 1]);
                    }

                    selected.Sort(reverse ? Collections.ReverseOrder<long>() : Comparator.NaturalOrder<long>());
                    int n = TestUtil.NextInt(Random(), 1, 5); // fewer than numDocs, so the queue fills up

                    Sort sort = new Sort(new SortedNumericSortField("val", SortField.Type.LONG, reverse, selector));
                    TopFieldDocs top = searcher.Search(MatchAllDocsQuery.INSTANCE, n, sort);
                    IList<long> actual = new List<long>();
                    foreach (ScoreDoc hit in top.scoreDocs)
                    {
                        actual.Add((long)((FieldDoc)hit).fields.GetValue(0));
                    }

                    AssertEquals(selector + " reverse=" + JavaText.Format(reverse), selected.SubList(0, n), actual);
                }
            }
        }

        IOUtils.Dispose(writer, dir);
    }

    /// <summary>
    /// Random multi-valued docs and updates, every doc read twice through advanceExact.
    /// </summary>
    public virtual void TestRandomAdvanceExactSameDocMultiValued()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.SetMaxDocValuesOverlays(1 + Random().NextInt(4)); // write the updates as delta overlays
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        int numDocs = AtLeast(50);
        Dictionary<string, long[]> expected = new Dictionary<string, long[]>();
        for (int i = 0; i < numDocs; i++)
        {
            long[] vals = new long[1 + Random().NextInt(4)];
            for (int j = 0; j < vals.Length; j++)
            {
                vals[j] = Random().NextInt(1000);
            }

            writer.AddDocument(Doc(i, vals));
            long[] sorted = (long[])vals.Clone();
            DummyArrays.Sort(sorted); // a sorted-numeric column returns its values ascending, keeping dups
            expected.Put("doc-" + i, sorted);
            if (Rarely())
            {
                writer.Commit();
            }
        }

        int numUpdates = AtLeast(20);
        for (int u = 0; u < numUpdates; u++)
        {
            int id = Random().NextInt(numDocs);
            long v = Random().NextInt(1000);
            writer.UpdateSortedNumericDocValue(new Term("id", "doc-" + id), "val", v);
            expected.Put("doc-" + id, new long[] { v });
            if (Rarely())
            {
                writer.Commit();
            }
        }

        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertReadsSameDocAgain(reader, expected);
        }

        IOUtils.Dispose(writer, dir);
    }

    /// <summary>
    /// Checks every doc of the reader, which must all have values and be live, twice: with
    /// advanceExact on every doc, and with nextDoc. Each time it reads a random prefix of the doc's
    /// values, calls advanceExact on the same doc again and checks that it reads all of the doc's
    /// values from the first one.
    /// </summary>
    private static void AssertReadsSameDocAgain(DirectoryReader reader, Dictionary<string, long[]> expected)
    {
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            LeafReader leaf = ctx.Reader();
            AssertNull(leaf.GetLiveDocs());
            Dictionary<int, string> ids = IdsByDoc(leaf);

            SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("val");
            for (int doc = 0; doc < leaf.MaxDoc(); doc++)
            {
                AssertTrue(dv.AdvanceExact(doc));
                AssertReadsDocAgain(dv, expected.GetValueOrDefault(ids.GetValueOrDefault(doc)));
            }

            dv = leaf.GetSortedNumericDocValues("val");
            int count = 0;
            for (int doc = dv.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = dv.NextDoc())
            {
                AssertReadsDocAgain(dv, expected.GetValueOrDefault(ids.GetValueOrDefault(doc)));
                count++;
            }

            AssertEquals(leaf.MaxDoc(), count);
        }
    }

    private static void AssertReadsDocAgain(SortedNumericDocValues dv, long[] expected)
    {
        int doc = dv.DocID();
        AssertEquals(expected.Length, dv.DocValueCount());
        int prefix = Random().NextInt(expected.Length + 1);
        for (int i = 0; i < prefix; i++)
        {
            AssertEquals("doc " + doc, expected[i], dv.NextValue());
        }

        AssertTrue(dv.AdvanceExact(doc));
        AssertEquals(expected.Length, dv.DocValueCount());
        long[] actual = new long[dv.DocValueCount()];
        for (int i = 0; i < actual.Length; i++)
        {
            actual[i] = dv.NextValue();
        }

        AssertArrayEquals("doc " + doc + " after reading " + prefix + " values", expected, actual);
    }

    /// <summary>
    /// Maps each doc of the leaf to its "id" term.
    /// </summary>
    private static Dictionary<int, string> IdsByDoc(LeafReader leaf)
    {
        Dictionary<int, string> idByDoc = new Dictionary<int, string>();
        Terms idTerms = leaf.Terms("id");
        if (idTerms == null)
        {
            return idByDoc;
        }

        TermsEnum te = idTerms.GetEnumerator();
        Lucene.Util.BytesRef term;
        while ((term = te.Next()) != null)
        {
            PostingsEnum pe = te.Postings(null, PostingsEnum.NONE);
            int d;
            while ((d = pe.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                idByDoc.Put(d, term.Utf8ToString());
            }
        }

        return idByDoc;
    }

    /// <summary>
    /// Collect field "val" for all live docs, keyed by the "id" stored term.
    /// </summary>
    private static IDictionary<string, long[]> Collect(DirectoryReader reader)
    {
        return Collect(reader, "val");
    }

    /// <summary>
    /// Collect the given sorted-numeric field for all live docs, keyed by the "id" stored term.
    /// </summary>
    private static IDictionary<string, long[]> Collect(DirectoryReader reader, string field)
    {
        IDictionary<string, long[]> result = new TreeMap<string, long[]>(StringComparer.Ordinal);
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            LeafReader lr = ctx.Reader();
            SortedNumericDocValues dv = lr.GetSortedNumericDocValues(field);
            if (dv == null)
            {
                continue;
            }

            Dictionary<int, string> idByDoc = IdsByDoc(lr);
            if (idByDoc.IsEmpty())
            {
                continue;
            }

            Bits liveDocs = lr.GetLiveDocs();
            int doc;
            while ((doc = dv.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
            {
                if (liveDocs != null && liveDocs.Get(doc) == false)
                {
                    continue;
                }

                int count = dv.DocValueCount();
                long[] arr = new long[count];
                for (int i = 0; i < count; i++)
                {
                    arr[i] = dv.NextValue();
                }

                result.Put(idByDoc.GetValueOrDefault(doc), arr);
            }
        }

        return result;
    }
}
