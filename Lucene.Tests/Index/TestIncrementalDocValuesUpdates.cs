using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Tests the incremental doc-values update path ({@link IndexWriterConfig#setMaxDocValuesOverlays}),
/// where a set-only update is stored as a sparse delta overlaid on the base column at read time and
/// the overlays are folded once they exceed the configured maximum.
/// </summary>
public class TestIncrementalDocValuesUpdates : LuceneTestCase
{
    private IndexWriterConfig IncrementalConfig()
    {
        return new IndexWriterConfig(new MockAnalyzer(Random())) { MaxDocValuesOverlays = TestUtil.NextInt(Random(), 1, 6) };
    }

    private static void AssertNumeric(IndexReader reader, string id, long expected)
    {
        AssertNumericField(reader, id, "val", expected);
    }

    /// <summary>
    /// Exercises the shipping default overlay budget under heavy stacking and repeated folding, which
    /// neither {@link #newIndexWriterConfig} (small randomized budget) nor {@link #incrementalConfig}
    /// (low range) reaches. Every update is resolved to its own generation via a reader reopen so
    /// overlays stack up to the budget and fold, across two independent numeric fields, and every
    /// value must still read back correctly. Occasional force-merges keep the segment (and open file
    /// handle) count bounded so it also runs under the default open-handle limit.
    /// </summary>
    public virtual void TestDefaultBudgetHeavyStackingAndFolding()
    {
        RandomLongValues randomValues = RandomLongValues.Random(Random());
        IndexWriterConfig conf = new IndexWriterConfig(new MockAnalyzer(Random())) { MaxDocValuesOverlays = IndexWriterConfig.DefaultMaxDocValuesOverlays };
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, conf))
        {
            int numDocs = AtLeast(50);
            Dictionary<string, long> expectedA = new Dictionary<string, long>();
            Dictionary<string, long> expectedB = new Dictionary<string, long>();
            for (int i = 0; i < numDocs; i++)
            {
                Document d = new Document();
                d.Add(new StringField("id", "d" + i, StringField.Store.No));
                d.Add(new NumericDocValuesField("a", i));
                d.Add(new NumericDocValuesField("b", -i));
                expectedA.Put("d" + i, (long)i);
                expectedB.Put("d" + i, (long)-i);
                w.AddDocument(d);
            }

            w.Commit();
            int updates = AtLeast(300);
            for (int i = 0; i < updates; i++)
            {
                string id = "d" + Random().NextInt(numDocs);
                long v = randomValues.NextValue();
                string field = Random().NextBoolean() ? "a" : "b";
                w.UpdateNumericDocValue(new Term("id", id), field, v);
                (field.Equals("a") ? expectedA : expectedB).Put(id, v);
                // Resolve each update into its own generation so overlays actually stack (and fold at the
                // budget) rather than collapsing into a single batched write.
                using (DirectoryReader r = DirectoryReader.Open(w))
                {
                    AssertNotNull(r);
                }

                if (Rarely())
                {
                    // Keep the segment count (hence the open-handle count) bounded.
                    w.ForceMerge(1 + Random().NextInt(2));
                }
            }

            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                foreach (KeyValuePair<string, long> e in expectedA.GetEntrySet())
                {
                    AssertNumericField(reader, e.Key, "a", e.Value);
                }

                foreach (KeyValuePair<string, long> e in expectedB.GetEntrySet())
                {
                    AssertNumericField(reader, e.Key, "b", e.Value);
                }
            }
        }
    }

    private static void AssertNumericField(IndexReader reader, string id, string field, long expected)
    {
        foreach (LeafReaderContext ctx in reader.Leaves)
        {
            TermsEnum te = ctx.Reader.GetTerms("id").GetIterator();
            if (te.SeekExact(new BytesRef(id)))
            {
                PostingsEnum pe = te.GetPostings(null);
                int doc = pe.NextDoc();
                NumericDocValues dv = ctx.Reader.GetNumericDocValues(field);
                AssertTrue(id + "." + field, dv.AdvanceExact(doc));
                AssertEquals(id + "." + field, expected, dv.LongValue);
                return;
            }
        }

        Fail("id not found: " + id);
    }

    /// <summary>
    /// Random set-only updates across many docs and fields, interleaved with reopens and merges.
    /// </summary>
    public virtual void TestRandomizedSetOnlyUpdates()
    {
        RandomLongValues randomValues = RandomLongValues.Random(Random());
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, IncrementalConfig()))
        {
            int numDocs = AtLeast(50);
            Dictionary<string, long> expected = new Dictionary<string, long>();
            for (int i = 0; i < numDocs; i++)
            {
                Document d = new Document();
                d.Add(new StringField("id", "d" + i, StringField.Store.No));
                d.Add(new NumericDocValuesField("val", i));
                expected.Put("d" + i, (long)i);
                w.AddDocument(d);
            }

            int updates = AtLeast(200);
            for (int i = 0; i < updates; i++)
            {
                string id = "d" + Random().NextInt(numDocs);
                long v = randomValues.NextValue();
                w.UpdateNumericDocValue(new Term("id", id), "val", v);
                expected.Put(id, v);
                if (Rarely())
                {
                    w.Commit();
                }

                if (Rarely())
                {
                    w.ForceMerge(1 + Random().NextInt(3));
                }
            }

            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                foreach (KeyValuePair<string, long> e in expected.GetEntrySet())
                {
                    AssertNumeric(reader, e.Key, e.Value);
                }
            }
        }
    }

    /// <summary>
    /// A merge flattens the overlay back into a single dense column that still reads the latest
    /// values.
    /// </summary>
    public virtual void TestMergeFlattensOverlay()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, IncrementalConfig()))
        {
            for (int i = 0; i < 20; i++)
            {
                Document d = new Document();
                d.Add(new StringField("id", "d" + i, StringField.Store.No));
                d.Add(new NumericDocValuesField("val", i));
                w.AddDocument(d);
            }

            for (int round = 0; round < 10; round++)
            {
                for (int i = 0; i < 20; i++)
                {
                    w.UpdateNumericDocValue(new Term("id", "d" + i), "val", 1000L + round * 100 + i);
                }
            }

            w.ForceMerge(1);
            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                AssertEquals(1, reader.Leaves.Count);
                for (int i = 0; i < 20; i++)
                {
                    AssertNumeric(reader, "d" + i, 1000L + 9 * 100 + i);
                }
            }
        }
    }

    /// <summary>
    /// Removing a value (null update) falls back to the dense rewrite and is observed as "no value".
    /// </summary>
    public virtual void TestResetRemovesValue()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, IncrementalConfig()))
        {
            Document d = new Document();
            d.Add(new StringField("id", "d0", StringField.Store.No));
            d.Add(new NumericDocValuesField("val", 5));
            w.AddDocument(d);
            w.UpdateNumericDocValue(new Term("id", "d0"), "val", 7);
            w.UpdateDocValues(new Term("id", "d0"), new NumericDocValuesField("val", null));
            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                LeafReaderContext ctx = reader.Leaves[0];
                NumericDocValues dv = ctx.Reader.GetNumericDocValues("val");
                AssertFalse("value should have been removed", dv.AdvanceExact(0));
            }
        }
    }

    /// <summary>
    /// An index whose updates were written with the feature disabled keeps working when it is enabled.
    /// </summary>
    public virtual void TestContinuesIndexWrittenWithFeatureDisabled()
    {
        using (Directory dir = NewDirectory())
        {
            using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { MaxDocValuesOverlays = 0 }))
            {
                for (int i = 0; i < 10; i++)
                {
                    Document d = new Document();
                    d.Add(new StringField("id", "d" + i, StringField.Store.No));
                    d.Add(new NumericDocValuesField("val", i));
                    w.AddDocument(d);
                }
                // dense update generations, written by the classic path
                for (int i = 0; i < 10; i++)
                {
                    w.UpdateNumericDocValue(new Term("id", "d" + i), "val", 100L + i);
                }

                w.Commit();
            }
            // reopen with the feature enabled and stack sparse deltas on top of the dense generations
            using (IndexWriter w = new IndexWriter(dir, IncrementalConfig()))
            {
                for (int i = 0; i < 10; i++)
                {
                    w.UpdateNumericDocValue(new Term("id", "d" + i), "val", 200L + i);
                }

                using (DirectoryReader reader = DirectoryReader.Open(w))
                {
                    for (int i = 0; i < 10; i++)
                    {
                        AssertNumeric(reader, "d" + i, 200L + i);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Repeatedly updating the whole corpus makes the delta generations cover the entire column; the
    /// writer then folds back to a single dense column (reclaiming the base) instead of overlaying an
    /// ever-denser delta. Checked here only for value correctness across the transition.
    /// </summary>
    public virtual void TestFoldsToDenseOnFullCorpusUpdates()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { MaxDocValuesOverlays = 2 }))
        {
            int numDocs = 40;
            for (int i = 0; i < numDocs; i++)
            {
                Document d = new Document();
                d.Add(new StringField("id", "d" + i, StringField.Store.No));
                d.Add(new NumericDocValuesField("val", i));
                w.AddDocument(d);
            }

            long expected = 0;
            for (int round = 0; round < 12; round++)
            {
                expected = 1000L + round;
                for (int i = 0; i < numDocs; i++)
                {
                    w.UpdateNumericDocValue(new Term("id", "d" + i), "val", expected + i);
                }

                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    AssertNumeric(reader, "d" + i, expected + i);
                }
            }
        }
    }

    /// <summary>
    /// Several updatable fields on the same docs, updated independently. Each field's overlay is
    /// tracked separately.
    /// </summary>
    public virtual void TestMultipleUpdatableFields()
    {
        RandomLongValues randomValues = RandomLongValues.Random(Random());
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, IncrementalConfig()))
        {
            int numDocs = AtLeast(40);
            int numFields = 3;
            long[][] expected = new long[numDocs][];

            for (int row = 0; row < expected.Length; row++)
            {
                expected[row] = new long[numFields];
            }

            for (int i = 0; i < numDocs; i++)
            {
                Document d = new Document();
                d.Add(new StringField("id", "d" + i, StringField.Store.No));
                for (int f = 0; f < numFields; f++)
                {
                    long v = i * 10L + f;
                    d.Add(new NumericDocValuesField("f" + f, v));
                    expected[i][f] = v;
                }

                w.AddDocument(d);
            }

            int updates = AtLeast(300);
            for (int u = 0; u < updates; u++)
            {
                int i = Random().NextInt(numDocs);
                int f = Random().NextInt(numFields);
                long v = randomValues.NextValue();
                w.UpdateNumericDocValue(new Term("id", "d" + i), "f" + f, v);
                expected[i][f] = v;
                if (Rarely())
                {
                    w.Commit();
                }

                if (Rarely())
                {
                    w.ForceMerge(1);
                }
            }

            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    for (int f = 0; f < numFields; f++)
                    {
                        AssertNumericField(reader, "d" + i, "f" + f, expected[i][f]);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Updates interleaved with deletes: deleted docs drop out, surviving docs keep their latest
    /// value.
    /// </summary>
    public virtual void TestUpdatesInterleavedWithDeletes()
    {
        RandomLongValues randomValues = RandomLongValues.Random(Random());
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, IncrementalConfig()))
        {
            int numDocs = AtLeast(60);
            Dictionary<string, long> expected = new Dictionary<string, long>();
            for (int i = 0; i < numDocs; i++)
            {
                Document d = new Document();
                d.Add(new StringField("id", "d" + i, StringField.Store.No));
                d.Add(new NumericDocValuesField("val", i));
                expected.Put("d" + i, (long)i);
                w.AddDocument(d);
            }

            int ops = AtLeast(300);
            for (int o = 0; o < ops; o++)
            {
                string id = "d" + Random().NextInt(numDocs);
                if (expected.ContainsKey(id) && Random().NextInt(6) == 0)
                {
                    w.DeleteDocuments(new Term("id", id));
                    expected.Remove(id);
                }
                else if (expected.ContainsKey(id))
                {
                    long v = randomValues.NextValue();
                    w.UpdateNumericDocValue(new Term("id", id), "val", v);
                    expected.Put(id, v);
                }

                if (Rarely())
                {
                    w.Commit();
                }
            }

            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                foreach (KeyValuePair<string, long> e in expected.GetEntrySet())
                {
                    AssertNumeric(reader, e.Key, e.Value);
                }
            }
        }
    }

    /// <summary>
    /// Doc-values updates on an index that is sorted on a different field: overlay docs are in the
    /// sorted order.
    /// </summary>
    public virtual void TestSortedIndexWithUpdates()
    {
        RandomLongValues randomValues = RandomLongValues.Random(Random());
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = IncrementalConfig();
            conf.IndexSort = new Sort(new SortField("sortkey", SortFieldType.Long));
            using (IndexWriter w = new IndexWriter(dir, conf))
            {
                int numDocs = AtLeast(40);
                Dictionary<string, long> expected = new Dictionary<string, long>();
                for (int i = 0; i < numDocs; i++)
                {
                    Document d = new Document();
                    d.Add(new StringField("id", "d" + i, StringField.Store.No));
                    d.Add(new NumericDocValuesField("sortkey", Random().NextInt(1000)));
                    d.Add(new NumericDocValuesField("val", i));
                    expected.Put("d" + i, (long)i);
                    w.AddDocument(d);
                }

                for (int u = 0; u < AtLeast(200); u++)
                {
                    string id = "d" + Random().NextInt(numDocs);
                    long v = randomValues.NextValue();
                    w.UpdateNumericDocValue(new Term("id", id), "val", v);
                    expected.Put(id, v);
                    if (Rarely())
                    {
                        w.Commit();
                    }
                }

                using (DirectoryReader reader = DirectoryReader.Open(w))
                {
                    foreach (KeyValuePair<string, long> e in expected.GetEntrySet())
                    {
                        AssertNumeric(reader, e.Key, e.Value);
                    }
                }
            }
        }
    }

    /// <summary>
    /// addIndexes(CodecReader...) flattens the source overlay into the destination, preserving the
    /// latest values.
    /// </summary>
    public virtual void TestAddIndexesFromUpdatedIndex()
    {
        RandomLongValues randomValues = RandomLongValues.Random(Random());
        using (Directory src = NewDirectory())
        using (Directory dst = NewDirectory())
        {
            Dictionary<string, long> expected = new Dictionary<string, long>();
            using (IndexWriter w = new IndexWriter(src, IncrementalConfig()))
            {
                int numDocs = AtLeast(30);
                for (int i = 0; i < numDocs; i++)
                {
                    Document d = new Document();
                    d.Add(new StringField("id", "d" + i, StringField.Store.No));
                    d.Add(new NumericDocValuesField("val", i));
                    expected.Put("d" + i, (long)i);
                    w.AddDocument(d);
                }

                for (int u = 0; u < AtLeast(150); u++)
                {
                    string id = "d" + Random().NextInt(numDocs);
                    long v = randomValues.NextValue();
                    w.UpdateNumericDocValue(new Term("id", id), "val", v);
                    expected.Put(id, v);
                }

                w.Commit();
            }

            using (IndexWriter w = new IndexWriter(dst, IncrementalConfig()))
            using (DirectoryReader src2 = DirectoryReader.Open(src))
            {
                CodecReader[] readers = new CodecReader[src2.Leaves.Count];
                for (int i = 0; i < readers.Length; i++)
                {
                    readers[i] = (CodecReader)src2.Leaves[i].Reader;
                }

                w.AddIndexes(readers);
                using (DirectoryReader reader = DirectoryReader.Open(w))
                {
                    foreach (KeyValuePair<string, long> e in expected.GetEntrySet())
                    {
                        AssertNumeric(reader, e.Key, e.Value);
                    }
                }
            }
        }
    }

    public virtual void TestBinarySetOnlyUpdates()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, IncrementalConfig()))
        {
            int numDocs = AtLeast(30);
            Dictionary<string, string> expected = new Dictionary<string, string>();
            for (int i = 0; i < numDocs; i++)
            {
                Document d = new Document();
                d.Add(new StringField("id", "d" + i, StringField.Store.No));
                d.Add(new BinaryDocValuesField("val", new BytesRef("v" + i)));
                expected.Put("d" + i, "v" + i);
                w.AddDocument(d);
            }

            int updates = AtLeast(120);
            for (int i = 0; i < updates; i++)
            {
                string id = "d" + Random().NextInt(numDocs);
                string v = "u" + Random().NextInt(1_000_000);
                w.UpdateBinaryDocValue(new Term("id", id), "val", new BytesRef(v));
                expected.Put(id, v);
                if (Rarely())
                {
                    w.ForceMerge(1);
                }
            }

            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                foreach (KeyValuePair<string, string> e in expected.GetEntrySet())
                {
                    bool found = false;
                    foreach (LeafReaderContext ctx in reader.Leaves)
                    {
                        TermsEnum te = ctx.Reader.GetTerms("id").GetIterator();
                        if (te.SeekExact(new BytesRef(e.Key)))
                        {
                            int doc = te.GetPostings(null).NextDoc();
                            BinaryDocValues dv = ctx.Reader.GetBinaryDocValues("val");
                            AssertTrue(e.Key, dv.AdvanceExact(doc));
                            AssertEquals(e.Key, new BytesRef(e.Value), dv.BinaryValue);
                            found = true;
                            break;
                        }
                    }

                    AssertTrue("id not found: " + e.Key, found);
                }
            }
        }
    }

    /// <summary>
    /// Doc-values updates on a skip-indexed field are rejected up front by {@link IndexWriter}. That
    /// pre-existing restriction is what lets the overlay assume a field's skipper always has a single
    /// producer (skippers are never overlaid), so the incremental path needs no special handling for
    /// them.
    /// </summary>
    public virtual void TestCannotUpdateSkipIndexedField()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, IncrementalConfig()))
        {
            Document d = new Document();
            d.Add(new StringField("id", "0", StringField.Store.No));
            d.Add(NumericDocValuesField.IndexedField("val", 1L));
            w.AddDocument(d);
            w.Commit();
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.UpdateNumericDocValue(new Term("id", "0"), "val", 2L));
            AssertTrue(e.GetMessage(), e.GetMessage().Contains("doc values skip index"));
        }
    }

    /// <summary>
    /// A reader that predates the feature rejects the index (before any codec) rather than misreading
    /// a delta as the whole column, and the overlay round-trips through the segments file.
    /// </summary>
    public virtual void TestOverlaySegmentRejectedByOlderReaders()
    {
        Directory dir = NewDirectory();
        using (IndexWriter w = new IndexWriter(dir, IncrementalConfig()))
        {
            Document d = new Document();
            d.Add(new StringField("id", "0", StringField.Store.No));
            d.Add(new NumericDocValuesField("val", 1L));
            w.AddDocument(d);
            w.Commit();
            w.UpdateNumericDocValue(new Term("id", "0"), "val", 2L); // writes a sparse overlay generation
            w.Commit();
        }
        // The commit records overlay generations, so its segments file is written at Version10_6; a
        // reader that only understands up to Version86 rejects it with IndexFormatTooNewException.
        AssertOldReaderRejects(dir);
        // And the current reader sees the overlay round-tripped through the segments file.
        AssertTrue(SegmentInfos.ReadLatestCommit(dir).AsList().Stream().AnyMatch(x => x.HasDocValuesOverlays));
        dir.Dispose();
    }

    /// <summary>
    /// After the deltas first fold back to a dense column, further updates must keep writing sparse
    /// deltas over that dense base rather than degrading to a full-column rewrite on every fold.
    /// </summary>
    public virtual void TestSparseFoldOverDenseBase()
    {
        int numDocs = 10;
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { MaxDocValuesOverlays = 1, MergePolicy = NoMergePolicy.Instance }))
        {
            for (int i = 0; i < numDocs; i++)
            {
                Document d = new Document();
                d.Add(new StringField("id", "d" + i, StringField.Store.No));
                d.Add(new NumericDocValuesField("val", i));
                w.AddDocument(d);
            }

            w.Commit();
            // Update every doc twice: the second round's coverage reaches maxDoc and folds to a dense
            // column, so the field's base becomes a dense generation rather than the core column.
            for (int round = 1; round <= 2; round++)
            {
                for (int i = 0; i < numDocs; i++)
                {
                    w.UpdateNumericDocValue(new Term("id", "d" + i), "val", 100L * round + i);
                }

                w.Commit();
            }
            // Now keep updating a single doc across two more folds over the dense base.
            for (int round = 0; round < 2; round++)
            {
                w.UpdateNumericDocValue(new Term("id", "d0"), "val", 999L + round);
                w.Commit();
            }
            // The last fold over the dense base must stay sparse: an overlay whose base is a dense
            // generation (!= -1) with a folded delta, not a full-column rewrite that clears the overlay.
            SegmentInfos sis = SegmentInfos.ReadLatestCommit(dir);
            AssertEquals(1, sis.Count);
            IDictionary<int, long[]> overlays = sis.GetInfo(0).DocValuesOverlays;
            AssertFalse("expected a sparse overlay over the dense base", overlays.IsEmpty());
            long[] packed = overlays.Values().GetEnumerator().Next();
            AssertTrue("base should be a dense generation, not the core column", packed[0] != -1);
            AssertTrue("expected at least one delta over the dense base", packed.Length >= 2);
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertNumeric(reader, "d0", 1000L);
                for (int i = 1; i < numDocs; i++)
                {
                    AssertNumeric(reader, "d" + i, 200L + i);
                }
            }

            TestUtil.CheckIndex(dir);
        }
    }

    /// <summary>
    /// Soft deletes are numeric doc-values updates on the soft-deletes field, so they ride the overlay
    /// path too. Marking docs across many commits folds that field's overlay (and folds it to a dense
    /// column once coverage crosses the threshold); liveness and the surviving values must stay
    /// correct throughout.
    /// </summary>
    public virtual void TestSoftDeletesOverOverlay()
    {
        string softField = "__soft_deletes";
        int numDocs = 20;
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))
        {
            SoftDeletesField = softField,
            MaxDocValuesOverlays = 2,
            MergePolicy = NoMergePolicy.Instance
        }))
        {
            for (int i = 0; i < numDocs; i++)
            {
                Document d = new Document();
                d.Add(new StringField("id", "d" + i, StringField.Store.No));
                d.Add(new NumericDocValuesField("val", i));
                w.AddDocument(d);
            }

            w.Commit();
            // Soft-delete every even doc, one commit each, so the soft-deletes field accrues deltas that
            // fold and eventually fold to a dense column (coverage reaches half the segment).
            for (int i = 0; i < numDocs; i += 2)
            {
                w.UpdateDocValues(new Term("id", "d" + i), new NumericDocValuesField(softField, 1L));
                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                AssertEquals(numDocs / 2, reader.NumDocs);
                for (int i = 1; i < numDocs; i += 2)
                {
                    AssertNumeric(reader, "d" + i, i);
                }
            }

            TestUtil.CheckIndex(dir);
        }
    }

    /// <summary>
    /// addIndexes(Directory...) copies segments as-is via copySegmentAsIs, so the copied segment must
    /// keep its doc-values overlay rather than flatten it the way the CodecReader path does.
    /// </summary>
    public virtual void TestAddIndexesDirectoryCarriesOverlay()
    {
        using (Directory src = NewDirectory())
        using (Directory dst = NewDirectory())
        {
            int numDocs = 10;
            IndexWriterConfig iwc = IncrementalConfig();
            iwc.MergePolicy = NoMergePolicy.Instance;
            using (IndexWriter w = new IndexWriter(src, iwc))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    Document d = new Document();
                    d.Add(new StringField("id", "d" + i, StringField.Store.No));
                    d.Add(new NumericDocValuesField("val", i));
                    w.AddDocument(d);
                }

                w.Commit();
                for (int i = 0; i < numDocs; i++)
                {
                    w.UpdateNumericDocValue(new Term("id", "d" + i), "val", 100L + i);
                }

                w.Commit();
                AssertTrue("source segment should carry an overlay", HasOverlay(src));
            }

            using (IndexWriter w = new IndexWriter(dst, new IndexWriterConfig(new MockAnalyzer(Random())) { MergePolicy = NoMergePolicy.Instance }))
            {
                w.AddIndexes(src);
                w.Commit();
                AssertTrue("copied segment should still carry the overlay", HasOverlay(dst));
                using (DirectoryReader reader = DirectoryReader.Open(w))
                {
                    for (int i = 0; i < numDocs; i++)
                    {
                        AssertNumeric(reader, "d" + i, 100L + i);
                    }
                }
            }

            TestUtil.CheckIndex(dst);
        }
    }

    private static bool HasOverlay(Directory dir)
    {
        foreach (SegmentCommitInfo si in SegmentInfos.ReadLatestCommit(dir))
        {
            if (si.DocValuesOverlays.IsEmpty() == false)
            {
                return true;
            }
        }

        return false;
    }

    private static void AssertOldReaderRejects(Directory dir)
    {
        string segmentsFile = SegmentInfos.GetLastCommitSegmentsFileName(dir);
        using (ChecksumIndexInput @in = dir.OpenChecksumInput(segmentsFile))
        {
            AssertEquals(CodecUtil.CodecMagic, CodecUtil.ReadBEInt(@in));
            ExpectThrows<IndexFormatTooNewException>(typeof(IndexFormatTooNewException), () => CodecUtil.CheckHeaderNoMagic(@in, "segments", SegmentInfos.Version74, SegmentInfos.Version86));
        }
    }
}
