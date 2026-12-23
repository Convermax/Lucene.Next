using static Lucene.Document.Column.ColumnBatchTestUtil;
using Lucene.Document;
using Lucene.Document.Column;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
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
public class TestColumnBatchIndexing : LuceneTestCase
{
    public virtual void TestMultipleColumns()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int[] allDocs = new[]
        {
            0,
            1,
            2
        };
        long[] numericValues = new long[]
        {
            100,
            200,
            300
        };
        BytesRef[] sortedValues = new[]
        {
            NewBytesRef("a"),
            NewBytesRef("b"),
            NewBytesRef("c")
        };
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("numeric", NumericDocValuesField.TYPE, allDocs, numericValues), new ArrayBinaryColumn("sorted", SortedDocValuesField.TYPE, allDocs, sortedValues)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues ndv = leaf.GetNumericDocValues("numeric");
        SortedDocValues sdv = leaf.GetSortedDocValues("sorted");
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, ndv.NextDoc());
            AssertEquals(numericValues[i], ndv.LongValue());
            AssertEquals(i, sdv.NextDoc());
            AssertEquals(sortedValues[i], sdv.LookupOrd(sdv.OrdValue()));
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestParentFieldIndexed()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetParentField("_parent");
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        long[] values = new long[]
        {
            1,
            2,
            3
        };
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("numeric", NumericDocValuesField.TYPE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        // Every batch doc should have the parent field
        NumericDocValues parentDv = leaf.GetNumericDocValues("_parent");
        AssertNotNull(parentDv);
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, parentDv.NextDoc());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestAddBatchOverMaxDocsRollsBackReservations()
    {
        int maxDocs = 10;
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            IndexWriter.SetMaxDocs(maxDocs);
            try
            {
                // Batch is larger than the cap — must throw without reserving any docs permanently.
                int oversized = maxDocs + 5;
                int[] docIds = new int[oversized];
                long[] values = new long[oversized];
                for (int i = 0; i < oversized; i++)
                {
                    docIds[i] = i;
                    values[i] = i;
                }

                ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(oversized, new ArrayLongColumn("v", NumericDocValuesField.TYPE, docIds, values)))));
                AssertTrue(e.GetMessage(), e.GetMessage().Contains("number of documents"));
                // If reservations leaked, even a single addDocument would now fail. Fill the index up
                // to the cap and then verify the next addDocument is the one that fails.
                for (int i = 0; i < maxDocs; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("v", i));
                    w.AddDocument(doc);
                }

                ArgumentException overflow = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("v", 999));
                    w.AddDocument(doc);
                }));
                AssertTrue(overflow.GetMessage(), overflow.GetMessage().Contains("number of documents"));
            }
            finally
            {
                IndexWriter.SetMaxDocs(IndexWriter.MAX_DOCS);
            }
        }

        dir.Dispose();
    }

    public virtual void TestParentFieldNameRejectedAsColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetParentField("_parent");
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config))
        {
            int[] docIds = new[]
            {
                0,
                1,
                2
            };
            long[] values = new long[]
            {
                1,
                2,
                3
            };
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(3, new ArrayLongColumn("_parent", NumericDocValuesField.TYPE, docIds, values)))));
            AssertTrue(e.GetMessage(), e.GetMessage().Contains("_parent"));
            AssertTrue(e.GetMessage(), e.GetMessage().Contains("reserved"));
        }

        dir.Dispose();
    }

    public virtual void TestMixedStoredAndNonStoredColumns()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType storedNumericType = new FieldType();
        storedNumericType.SetStored(true);
        storedNumericType.SetDocValuesType(DocValuesType.NUMERIC);
        storedNumericType.Freeze();
        int[] allDocs = new[]
        {
            0,
            1,
            2
        };
        long[] storedValues = new long[]
        {
            100,
            200,
            300
        };
        long[] dvOnlyValues = new long[]
        {
            1,
            2,
            3
        };
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("stored_field", storedNumericType, allDocs, storedValues), new ArrayLongColumn("dv_only", NumericDocValuesField.TYPE, allDocs, dvOnlyValues)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        // Verify stored field
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < 3; i++)
        {
            Lucene.Document.Document doc = storedFields.Document(i);
            AssertEquals(storedValues[i], doc.GetField("stored_field").NumericValue().LongValue());
            // non-stored column should not appear
            AssertNull(doc.GetField("dv_only"));
        }

        // Verify both doc values columns
        NumericDocValues storedDv = leaf.GetNumericDocValues("stored_field");
        NumericDocValues dvOnly = leaf.GetNumericDocValues("dv_only");
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, storedDv.NextDoc());
            AssertEquals(storedValues[i], storedDv.LongValue());
            AssertEquals(i, dvOnly.NextDoc());
            AssertEquals(dvOnlyValues[i], dvOnly.LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestColumnWithNoneDocValuesTypeAndNoPointsThrows()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // FieldType with NONE doc values type and no points
        FieldType badType = new FieldType();
        badType.Freeze();
        int[] docIds = new[]
        {
            0
        };
        long[] values = new long[]
        {
            1
        };
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayLongColumn("bad", badType, docIds, values)))));
        // Writer should still be usable after the failure
        w.AddBatch(SimpleBatch(1, new ArrayLongColumn("numeric", NumericDocValuesField.TYPE, new int[] { 0 }, new long[] { 42 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues dv = leaf.GetNumericDocValues("numeric");
        AssertNotNull(dv);
        // The failed batch's doc was marked deleted; the successful batch's doc is still live
        int doc = dv.NextDoc();
        AssertTrue(doc != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(42, dv.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseColumnCountMismatchThrows()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // 2 values but batch expects 3 documents
        long[] values = new long[]
        {
            10,
            20
        };
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(3, new ArrayDenseLongColumn("val", NumericDocValuesField.TYPE, values)))));
        // Writer should still be usable after the failure — use a different field to avoid
        // the partially-written DV entries from the failed batch
        w.AddBatch(SimpleBatch(1, new ArrayDenseLongColumn("val2", NumericDocValuesField.TYPE, new long[] { 42 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues dv = leaf.GetNumericDocValues("val2");
        AssertNotNull(dv);
        int doc = dv.NextDoc();
        AssertTrue(doc != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(42, dv.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseColumnTooManyValuesThrows()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // 5 values but batch only has 3 documents
        long[] values = new long[]
        {
            10,
            20,
            30,
            40,
            50
        };
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(3, new ArrayDenseLongColumn("val", NumericDocValuesField.TYPE, values)))));
        // Writer should still be usable — no values were written past numDocs
        w.AddBatch(SimpleBatch(1, new ArrayDenseLongColumn("val2", NumericDocValuesField.TYPE, new long[] { 42 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues dv = leaf.GetNumericDocValues("val2");
        AssertNotNull(dv);
        int doc = dv.NextDoc();
        AssertTrue(doc != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(42, dv.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparseStoredFieldPreservesNumDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType storedOnly = new FieldType();
        storedOnly.SetStored(true);
        storedOnly.Freeze();
        // 5 batch docs, but only docs 1 and 3 have a stored value.
        int[] docIds = new[]
        {
            1,
            3
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("one"),
            NewBytesRef("three")
        };
        w.AddBatch(SimpleBatch(5, new ArrayBinaryColumn("field", storedOnly, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(5, leaf.MaxDoc());
        StoredFields storedFields = leaf.StoredFields();
        AssertNull(storedFields.Document(0).GetField("field"));
        AssertEquals(NewBytesRef("one"), storedFields.Document(1).GetField("field").BinaryValue());
        AssertNull(storedFields.Document(2).GetField("field"));
        AssertEquals(NewBytesRef("three"), storedFields.Document(3).GetField("field").BinaryValue());
        AssertNull(storedFields.Document(4).GetField("field"));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparseIndexedFieldsPreservesNumDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType indexedType = new FieldType();
        indexedType.SetIndexOptions(IndexOptions.DOCS);
        indexedType.SetOmitNorms(true);
        indexedType.SetTokenized(false);
        indexedType.Freeze();
        // 6 batch docs, only docs 2 and 5 have a term.
        int[] docIds = new[]
        {
            2,
            5
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("a"),
            NewBytesRef("b")
        };
        w.AddBatch(SimpleBatch(6, new ArrayBinaryColumn("tag", indexedType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(6, leaf.MaxDoc());
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(new TermQuery(new Term("tag", "a"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("tag", "b"))));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparseRowMixedWithDenseDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType storedOnly = new FieldType();
        storedOnly.SetStored(true);
        storedOnly.Freeze();
        // Row-sparse stored column: only docs 0 and 3 have a stored value.
        int[] storedDocIds = new[]
        {
            0,
            3
        };
        BytesRef[] storedValues = new[]
        {
            NewBytesRef("first"),
            NewBytesRef("fourth")
        };
        // Dense DV column covering every doc.
        long[] dvValues = new long[]
        {
            100,
            200,
            300,
            400
        };
        w.AddBatch(SimpleBatch(4, new ArrayBinaryColumn("stored", storedOnly, storedDocIds, storedValues), new ArrayDenseLongColumn("dv", NumericDocValuesField.TYPE, dvValues)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(4, leaf.MaxDoc());
        StoredFields storedFields = leaf.StoredFields();
        AssertEquals(NewBytesRef("first"), storedFields.Document(0).GetField("stored").BinaryValue());
        AssertNull(storedFields.Document(1).GetField("stored"));
        AssertNull(storedFields.Document(2).GetField("stored"));
        AssertEquals(NewBytesRef("fourth"), storedFields.Document(3).GetField("stored").BinaryValue());
        NumericDocValues dv = leaf.GetNumericDocValues("dv");
        for (int i = 0; i < dvValues.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(dvValues[i], dv.LongValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparseBatchMatchesDocByDoc()
    {
        FieldType storedIndexed = new FieldType(StringField.TYPE_STORED);
        storedIndexed.Freeze();
        // 7 docs; only docs 1, 2, and 5 have values for the row column.
        int[] docIds = new[]
        {
            1,
            2,
            5
        };
        string[] values = new[]
        {
            "alpha",
            "beta",
            "gamma"
        };
        int totalDocs = 7;
        // --- Batch path ---
        Lucene.Store.Directory batchDir = NewDirectory();
        Lucene.Index.IndexWriterConfig batchIwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        batchIwc.SetRAMBufferSizeMB(16);
        batchIwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        using (Lucene.Index.IndexWriter batchW = new Lucene.Index.IndexWriter(batchDir, batchIwc))
        {
            BytesRef[] refs = new BytesRef[values.Length];
            for (int i = 0; i < values.Length; i++)
            {
                refs[i] = NewBytesRef(values[i]);
            }

            // StringField stores as STRING — use the matching storedType so stored-value round-trip is
            // comparable between the two paths.
            batchW.AddBatch(SimpleBatch(totalDocs, new ArrayBinaryColumn("field", storedIndexed, docIds, refs, StoredValue.Type.STRING)));
        }

        Lucene.Store.Directory singleDir = NewDirectory();
        Lucene.Index.IndexWriterConfig singleIwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        singleIwc.SetRAMBufferSizeMB(16);
        singleIwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        using (Lucene.Index.IndexWriter singleW = new Lucene.Index.IndexWriter(singleDir, singleIwc))
        {
            int next = 0;
            for (int d = 0; d < totalDocs; d++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                if (next < docIds.Length && docIds[next] == d)
                {
                    doc.Add(new StringField("field", values[next], Field.Store.YES));
                    next++;
                }

                singleW.AddDocument(doc);
            }

            singleW.ForceMerge(1);
        }

        using (Lucene.Index.DirectoryReader batchR = DirectoryReader.Open(batchDir))
        using (Lucene.Index.DirectoryReader singleR = DirectoryReader.Open(singleDir))
        {
            LeafReader batchLeaf = GetOnlyLeafReader(batchR);
            LeafReader singleLeaf = GetOnlyLeafReader(singleR);
            AssertEquals(singleLeaf.MaxDoc(), batchLeaf.MaxDoc());
            AssertEquals(totalDocs, batchLeaf.MaxDoc());
            StoredFields batchStored = batchLeaf.StoredFields();
            StoredFields singleStored = singleLeaf.StoredFields();
            for (int d = 0; d < totalDocs; d++)
            {
                IndexableField bf = batchStored.Document(d).GetField("field");
                IndexableField sf = singleStored.Document(d).GetField("field");
                if (sf == null)
                {
                    AssertNull("doc " + d + " should have no stored field", bf);
                }
                else
                {
                    AssertNotNull("doc " + d + " should have a stored field", bf);
                    AssertEquals(sf.StringValue(), bf.StringValue());
                }
            }

            IndexSearcher batchSearcher = new IndexSearcher(batchR);
            IndexSearcher singleSearcher = new IndexSearcher(singleR);
            foreach (string v in values)
            {
                Term t = new Term("field", v);
                AssertEquals(singleSearcher.Count(new TermQuery(t)), batchSearcher.Count(new TermQuery(t)));
            }
        }

        batchDir.Dispose();
        singleDir.Dispose();
    }

    public virtual void TestRowColumnOutOfOrderDocIdThrows()
    {
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            FieldType storedOnly = new FieldType();
            storedOnly.SetStored(true);
            storedOnly.Freeze();
            int[] docIds = new[]
            {
                2,
                1
            };
            BytesRef[] values = new[]
            {
                NewBytesRef("a"),
                NewBytesRef("b")
            };
            ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("f", storedOnly, docIds, values)))));
        }

        dir.Dispose();
    }

    public virtual void TestRowColumnOutOfRangeDocIdThrows()
    {
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            FieldType storedOnly = new FieldType();
            storedOnly.SetStored(true);
            storedOnly.Freeze();
            // Batch size 3, but the column advertises a value at doc 5.
            int[] docIds = new[]
            {
                5
            };
            BytesRef[] values = new[]
            {
                NewBytesRef("oob")
            };
            ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("f", storedOnly, docIds, values)))));
        }

        dir.Dispose();
    }

    public virtual void TestVectorMixedWithLongAndBinary()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.DOT_PRODUCT);
        float[][] vectors = new[]
        {
            new[]
            {
                0.6F,
                0.8F
            },
            new[]
            {
                0.8F,
                0.6F
            },
            new[]
            {
                1.0F,
                0.0F
            }
        };
        long[] longs = new long[]
        {
            10,
            20,
            30
        };
        BytesRef[] bins = new[]
        {
            NewBytesRef("a"),
            NewBytesRef("b"),
            NewBytesRef("c")
        };
        int[] ids = new[]
        {
            0,
            1,
            2
        };
        w.AddBatch(SimpleBatch(3, new ArrayDenseFloatVectorColumn("v", vectorType, vectors), new ArrayLongColumn("num", NumericDocValuesField.TYPE, ids, longs), new ArrayBinaryColumn("bin", BinaryDocValuesField.TYPE, ids, bins)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues nums = leaf.GetNumericDocValues("num");
        BinaryDocValues binDv = leaf.GetBinaryDocValues("bin");
        FloatVectorValues vec = leaf.GetFloatVectorValues("v");
        KnnVectorValues.DocIndexIterator it = vec.GetEnumerator();
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, nums.NextDoc());
            AssertEquals(longs[i], nums.LongValue());
            AssertEquals(i, binDv.NextDoc());
            AssertEquals(bins[i], binDv.BinaryValue());
            AssertEquals(i, it.NextDoc());
            AssertArrayEquals(vectors[i], vec.VectorValue(it.Index()), 0F);
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestVectorAcrossMultipleBatches()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy()));
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        float[][] firstBatch = new[]
        {
            new[]
            {
                1F,
                1F
            },
            new[]
            {
                2F,
                2F
            }
        };
        float[][] secondBatch = new[]
        {
            new[]
            {
                3F,
                3F
            },
            new[]
            {
                4F,
                4F
            },
            new[]
            {
                5F,
                5F
            }
        };
        w.AddBatch(SimpleBatch(2, new ArrayDenseFloatVectorColumn("v", vectorType, firstBatch)));
        w.AddBatch(SimpleBatch(3, new ArrayDenseFloatVectorColumn("v", vectorType, secondBatch)));
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        FloatVectorValues values = leaf.GetFloatVectorValues("v");
        KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
        IList<float[]> collected = new List<float[]>();
        while (it.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
        {
            collected.Add((float[])values.VectorValue(it.Index()).Clone());
        }

        // Merge order is not guaranteed when batches flush to separate segments,
        // so compare as a sorted set rather than by doc-ID position.
        IComparer<float[]> byFirst = Comparator.ComparingDouble<float[]>(((v) => v[0]));
        collected.Sort(byFirst);
        float[][] expected = new[]
        {
            firstBatch[0],
            firstBatch[1],
            secondBatch[0],
            secondBatch[1],
            secondBatch[2]
        };
        DummyArrays.Sort(expected, byFirst);
        AssertEquals(expected.Length, collected.Count);
        for (int i = 0; i < expected.Length; i++)
        {
            AssertArrayEquals(expected[i], collected[i], 0F);
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyVectorColumnRejected()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // A field type alone is not enough — every batch must have at least one column with data,
        // and a vector-only column with no values is the equivalent of "no documents have this
        // vector".
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        int[] anchorIds = new[]
        {
            0,
            1
        };
        long[] anchorVals = new[]
        {
            0L,
            1L
        };
        w.AddBatch(SimpleBatch(2, new ArrayFloatVectorColumn("v", vectorType, new int[0], new float[0][]), new ArrayLongColumn("anchor", NumericDocValuesField.TYPE, anchorIds, anchorVals)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        FloatVectorValues values = leaf.GetFloatVectorValues("v");
        if (values != null)
        {
            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, values.GetEnumerator().NextDoc());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestParentFieldWithVectorBatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetParentField("_parent");
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        float[][] vectors = new[]
        {
            new[]
            {
                1F,
                0F
            },
            new[]
            {
                0F,
                1F
            },
            new[]
            {
                1F,
                1F
            }
        };
        w.AddBatch(SimpleBatch(3, new ArrayDenseFloatVectorColumn("v", vectorType, vectors)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues parentDv = leaf.GetNumericDocValues("_parent");
        AssertNotNull(parentDv);
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, parentDv.NextDoc());
        }

        FloatVectorValues values = leaf.GetFloatVectorValues("v");
        KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, it.NextDoc());
            AssertArrayEquals(vectors[i], values.VectorValue(it.Index()), 0F);
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestLongTupleCursorThrowMidBatchRecovers()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        // 5-doc batch; LongTupleCursor#nextDoc throws at index 2 (during column pass).
        int[] docIds = new[]
        {
            0,
            1,
            2,
            3,
            4
        };
        long[] values = new long[]
        {
            10,
            20,
            30,
            40,
            50
        };
        InvalidOperationException expected = new InvalidOperationException("boom-long");
        Exception actual = ExpectThrows(typeof(Exception), (() => w.AddBatch(SimpleBatch(5, new ThrowingLongColumn("v", NumericDocValuesField.TYPE, docIds, values, 2, expected)))));
        AssertSame(expected, actual);
        // Force the failed batch's DWPT to flush so the cleanup-induced fully-deleted
        // segment is pruned before the recovery starts a new one.
        w.Commit();
        // Recovery: another batch and a doc-by-doc add must succeed.
        int[] recoveryIds = new[]
        {
            0,
            1
        };
        long[] recoveryVals = new long[]
        {
            100,
            200
        };
        w.AddBatch(SimpleBatch(2, new ArrayLongColumn("v", NumericDocValuesField.TYPE, recoveryIds, recoveryVals)));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("v", 999));
        w.AddDocument(doc);
        // The failed batch's 5 reserved doc-ids are all marked deleted, the resulting
        // fully-deleted segment is pruned at flush time, so only the recovery work
        // remains visible.
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(2 + 1, leaf.MaxDoc());
        AssertEquals(2 + 1, leaf.NumDocs());
        NumericDocValues dv = leaf.GetNumericDocValues("v");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(100, dv.LongValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(200, dv.LongValue());
        AssertEquals(2, dv.NextDoc());
        AssertEquals(999, dv.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestLongValuesCursorThrowMidBatchRecovers()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        // 6-doc dense batch; LongValuesCursor#fillDocValues throws partway (after 3 fills).
        long[] values = new long[]
        {
            1,
            2,
            3,
            4,
            5,
            6
        };
        InvalidOperationException expected = new InvalidOperationException("boom-dense");
        Exception actual = ExpectThrows(typeof(Exception), (() => w.AddBatch(SimpleBatch(6, new ThrowingDenseLongColumn("v", NumericDocValuesField.TYPE, values, 3, expected)))));
        AssertSame(expected, actual);
        // Force the failed batch's DWPT to flush so the cleanup-induced fully-deleted
        // segment is pruned before the recovery starts a new one.
        w.Commit();
        // Recovery via a single addDocument followed by another addBatch.
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("v", 777));
        w.AddDocument(doc);
        int[] recoveryIds = new[]
        {
            0,
            1
        };
        long[] recoveryVals = new long[]
        {
            111,
            222
        };
        w.AddBatch(SimpleBatch(2, new ArrayLongColumn("v", NumericDocValuesField.TYPE, recoveryIds, recoveryVals)));
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(1 + 2, leaf.MaxDoc());
        AssertEquals(1 + 2, leaf.NumDocs());
        NumericDocValues dv = leaf.GetNumericDocValues("v");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(777, dv.LongValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(111, dv.LongValue());
        AssertEquals(2, dv.NextDoc());
        AssertEquals(222, dv.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBinaryTupleCursorThrowMidBatchRecovers()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        int[] docIds = new[]
        {
            0,
            1,
            2,
            3
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("a"),
            NewBytesRef("b"),
            NewBytesRef("c"),
            NewBytesRef("d")
        };
        InvalidOperationException expected = new InvalidOperationException("boom-binary");
        Exception actual = ExpectThrows(typeof(Exception), (() => w.AddBatch(SimpleBatch(4, new ThrowingBinaryColumn("b", BinaryDocValuesField.TYPE, docIds, values, 1, expected)))));
        AssertSame(expected, actual);
        // Force the failed batch's DWPT to flush so the cleanup-induced fully-deleted
        // segment is pruned before the recovery starts a new one.
        w.Commit();
        int[] recoveryIds = new[]
        {
            0
        };
        BytesRef[] recoveryVals = new[]
        {
            NewBytesRef("ok")
        };
        w.AddBatch(SimpleBatch(1, new ArrayBinaryColumn("b", BinaryDocValuesField.TYPE, recoveryIds, recoveryVals)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(1, leaf.MaxDoc());
        AssertEquals(1, leaf.NumDocs());
        BinaryDocValues dv = leaf.GetBinaryDocValues("b");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(NewBytesRef("ok"), dv.BinaryValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestVectorTupleCursorThrowMidBatchRecovers()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        float[][] values = new[]
        {
            new[]
            {
                1F,
                1F
            },
            new[]
            {
                2F,
                2F
            },
            new[]
            {
                3F,
                3F
            }
        };
        InvalidOperationException expected = new InvalidOperationException("boom-vector");
        Exception actual = ExpectThrows(typeof(Exception), (() => w.AddBatch(SimpleBatch(3, new ThrowingFloatVectorColumn("v", vectorType, docIds, values, 1, expected)))));
        AssertSame(expected, actual);
        // Force the failed batch's DWPT to flush so the cleanup-induced fully-deleted
        // segment is pruned before the recovery starts a new one.
        w.Commit();
        // Recover with a clean vector batch.
        float[][] recovery = new[]
        {
            new[]
            {
                4F,
                4F
            }
        };
        w.AddBatch(SimpleBatch(1, new ArrayDenseFloatVectorColumn("v", vectorType, recovery)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(1, leaf.MaxDoc());
        AssertEquals(1, leaf.NumDocs());
        FloatVectorValues vv = leaf.GetFloatVectorValues("v");
        KnnVectorValues.DocIndexIterator it = vv.GetEnumerator();
        AssertEquals(0, it.NextDoc());
        AssertArrayEquals(recovery[0], vv.VectorValue(it.Index()), 0F);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseVectorValidationFailureRecovers()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);

        // the failed batch stays in the same segment as the recovery batch, so flush checks that the
        // vectors writer was left consistent
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        float[][] bad = new float[][] { new float[] { 1F, 1F }, new float[] { 2F, 2F }, new float[] { float.NaN, 3F }, new float[] { 4F, 4F } };
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddBatch(SimpleBatch(4, new ArrayDenseFloatVectorColumn("v", vectorType, bad))));
        float[][] recovery = new float[][] { new float[] { 5F, 5F }, new float[] { 6F, 6F } };
        w.AddBatch(SimpleBatch(2, new ArrayDenseFloatVectorColumn("v", vectorType, recovery)));

        DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(6, leaf.MaxDoc());
        AssertEquals(2, leaf.NumDocs());
        Bits liveDocs = leaf.GetLiveDocs();
        FloatVectorValues vv = leaf.GetFloatVectorValues("v");
        KnnVectorValues.DocIndexIterator it = vv.GetEnumerator();
        int live = 0;
        for (int doc = it.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = it.NextDoc())
        {
            if (liveDocs.Get(doc))
            {
                AssertEquals(4 + live, doc);
                AssertArrayEquals(recovery[live++], vv.VectorValue(it.Index()), 0F);
            }
        }

        AssertEquals(2, live);

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestEmptyBatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        w.AddBatch(SimpleBatch(0));
        // Writer still functions for follow-up work.
        w.AddBatch(SimpleBatch(1, new ArrayLongColumn("v", NumericDocValuesField.TYPE, new int[] { 0 }, new long[] { 42 })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(1, leaf.MaxDoc());
        NumericDocValues dv = leaf.GetNumericDocValues("v");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(42, dv.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultipleBatchesIntoOneSegment()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("v", NumericDocValuesField.TYPE, new int[] { 0, 1, 2 }, new long[] { 10, 20, 30 })));
        w.AddBatch(SimpleBatch(2, new ArrayLongColumn("v", NumericDocValuesField.TYPE, new int[] { 0, 1 }, new long[] { 40, 50 })));
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(5, leaf.MaxDoc());
        NumericDocValues dv = leaf.GetNumericDocValues("v");
        long[] expected = new long[]
        {
            10,
            20,
            30,
            40,
            50
        };
        for (int i = 0; i < expected.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(expected[i], dv.LongValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Stored fields appearing in a later batch are correctly aligned to their docIDs even when
    /// earlier batches in the same segment had no stored columns.
    /// </summary>
    public virtual void TestStoredFieldsAppearAfterStoredFreeBatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        // Batch A: 3 docs, indexed-only string column (no stored).
        BytesRef[] ids = new[]
        {
            NewBytesRef("a"),
            NewBytesRef("b"),
            NewBytesRef("c")
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("id", StringField.TYPE_NOT_STORED, new int[] { 0, 1, 2 }, ids)));
        // Batch B: 3 docs, one stored numeric column.
        FieldType storedNumericType = new FieldType();
        storedNumericType.SetStored(true);
        storedNumericType.SetDocValuesType(DocValuesType.NUMERIC);
        storedNumericType.Freeze();
        long[] storedValues = new long[]
        {
            100,
            200,
            300
        };
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("v", storedNumericType, new int[] { 0, 1, 2 }, storedValues)));
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(6, leaf.MaxDoc());
        StoredFields storedFields = leaf.StoredFields();
        // Docs 0..2 (batch A) had no stored column — empty frames retroactively filled in.
        for (int i = 0; i < 3; i++)
        {
            Lucene.Document.Document doc = storedFields.Document(i);
            AssertNull("doc " + i + " should have no stored 'v' field", doc.GetField("v"));
        }

        // Docs 3..5 (batch B) have the stored numeric value.
        for (int i = 0; i < 3; i++)
        {
            Lucene.Document.Document doc = storedFields.Document(3 + i);
            AssertEquals(storedValues[i], doc.GetField("v").NumericValue().LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// When no batch in the segment has a stored column, the segment opens cleanly and stored-field
    /// reads return empty docs.
    /// </summary>
    public virtual void TestNoStoredFieldsAcrossSegment()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy()));
        // Two indexed-only batches (no stored column anywhere).
        BytesRef[] idsA = new[]
        {
            NewBytesRef("a"),
            NewBytesRef("b")
        };
        w.AddBatch(SimpleBatch(2, new ArrayBinaryColumn("id", StringField.TYPE_NOT_STORED, new int[] { 0, 1 }, idsA)));
        BytesRef[] idsB = new[]
        {
            NewBytesRef("c"),
            NewBytesRef("d"),
            NewBytesRef("e")
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("id", StringField.TYPE_NOT_STORED, new int[] { 0, 1, 2 }, idsB)));
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(5, leaf.MaxDoc());
        // Indexed values are still searchable.
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(1, s.Count(new TermQuery(new Term("id", "a"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("id", "e"))));
        // Stored reads return empty docs for every batch-local doc-id.
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < leaf.MaxDoc(); i++)
        {
            Lucene.Document.Document doc = storedFields.Document(i);
            AssertTrue("doc " + i + " should have no stored fields", doc.GetFields().IsEmpty());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Interleaving addBatch and addDocument keeps doc-ids contiguous and values consistent.
    /// </summary>
    public virtual void TestAddBatchInterleavedWithAddDocument()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        // batch (3) → doc → batch (2) → doc, expecting docs 0..6 in order.
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("v", NumericDocValuesField.TYPE, new int[] { 0, 1, 2 }, new long[] { 10, 20, 30 })));
        Lucene.Document.Document d3 = new Lucene.Document.Document();
        d3.Add(new NumericDocValuesField("v", 40));
        w.AddDocument(d3);
        w.AddBatch(SimpleBatch(2, new ArrayLongColumn("v", NumericDocValuesField.TYPE, new int[] { 0, 1 }, new long[] { 50, 60 })));
        Lucene.Document.Document d6 = new Lucene.Document.Document();
        d6.Add(new NumericDocValuesField("v", 70));
        w.AddDocument(d6);
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(7, leaf.MaxDoc());
        NumericDocValues dv = leaf.GetNumericDocValues("v");
        long[] expected = new long[]
        {
            10,
            20,
            30,
            40,
            50,
            60,
            70
        };
        for (int i = 0; i < expected.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(expected[i], dv.LongValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestAddBatchWithDeletes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType idType = new FieldType(StringField.TYPE_NOT_STORED);
        idType.Freeze();
        BytesRef[] ids = new[]
        {
            NewBytesRef("a"),
            NewBytesRef("b"),
            NewBytesRef("c"),
            NewBytesRef("d")
        };
        int[] docIds = new[]
        {
            0,
            1,
            2,
            3
        };
        w.AddBatch(SimpleBatch(4, new ArrayBinaryColumn("id", idType, docIds, ids)));
        w.DeleteDocuments(new Term("id", "b"));
        w.DeleteDocuments(new TermQuery(new Term("id", "d")));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(0, s.Count(new TermQuery(new Term("id", "b"))));
        AssertEquals(0, s.Count(new TermQuery(new Term("id", "d"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("id", "a"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("id", "c"))));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIndexSortWithAddBatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetIndexSort(new Sort(new SortField("sort", SortField.Type.LONG)));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        // Out-of-order: input is 30, 10, 20 — segment should reorder to 10, 20, 30.
        long[] values = new long[]
        {
            30,
            10,
            20
        };
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("sort", NumericDocValuesField.TYPE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(3, leaf.MaxDoc());
        NumericDocValues dv = leaf.GetNumericDocValues("sort");
        long[] sorted = new long[]
        {
            10,
            20,
            30
        };
        for (int i = 0; i < sorted.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(sorted[i], dv.LongValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestForceMergeMixedOriginSegments()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // Pin a non-mock merge policy: MockRandomMergePolicy.reorder may reverse doc-ids during
        // merge, which is legitimate behavior but defeats the strict per-doc-id assertions below.
        // Also disable auto-flush so the 3 addDocument calls land in a single segment; otherwise a
        // randomized tiny maxBufferedDocs splits them into multiple small segments and TMP's
        // size-sorted forceMerge can interleave them with the addBatch segment.
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        // Segment A via addDocument: values 10, 20, 30.
        for (int i = 0; i < 3; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("v", 10L * (i + 1)));
            w.AddDocument(doc);
        }

        w.Commit();
        // Segment B via addBatch: values 40, 50, 60.
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("v", NumericDocValuesField.TYPE, new int[] { 0, 1, 2 }, new long[] { 40, 50, 60 })));
        w.Commit();
        w.ForceMerge(1);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        AssertEquals(6, leaf.MaxDoc());
        NumericDocValues dv = leaf.GetNumericDocValues("v");
        long[] expected = new long[]
        {
            10,
            20,
            30,
            40,
            50,
            60
        };
        for (int i = 0; i < expected.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(expected[i], dv.LongValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Multiple threads calling addBatch concurrently on the same writer produce a consistent index
    /// with every doc reachable by its unique id and the expected total doc count.
    /// </summary>
    public virtual void TestConcurrentAddBatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numThreads = 4;
        int batchesPerThread = 5;
        int docsPerBatch = 10;
        CountDownLatch start = new CountDownLatch(1);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        for (int t = 0; t < numThreads; t++)
        {
            int threadIdx = t;
            threads[t] = new ThreadWrapper((() =>
            {
                try
                {
                    start.Await();
                    int[] docIds = new int[docsPerBatch];
                    for (int i = 0; i < docsPerBatch; i++)
                    {
                        docIds[i] = i;
                    }

                    for (int b = 0; b < batchesPerThread; b++)
                    {
                        BytesRef[] ids = new BytesRef[docsPerBatch];
                        for (int i = 0; i < docsPerBatch; i++)
                        {
                            ids[i] = NewBytesRef("t" + threadIdx + "_b" + b + "_d" + i);
                        }

                        w.AddBatch(SimpleBatch(docsPerBatch, new ArrayBinaryColumn("id", StringField.TYPE_NOT_STORED, docIds, ids)));
                    }
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException(e.Message, e);
                }
            }));
            threads[t].Start();
        }

        start.CountDown();
        foreach (ThreadWrapper th in threads)
        {
            th.Join();
        }

        int totalDocs = numThreads * batchesPerThread * docsPerBatch;
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        AssertEquals(totalDocs, r.NumDocs());
        IndexSearcher s = new IndexSearcher(r);
        for (int t = 0; t < numThreads; t++)
        {
            for (int b = 0; b < batchesPerThread; b++)
            {
                for (int i = 0; i < docsPerBatch; i++)
                {
                    Term term = new Term("id", "t" + t + "_b" + b + "_d" + i);
                    AssertEquals("missing " + term, 1, s.Count(new TermQuery(term)));
                }
            }
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Per-doc payload covering the union of column types we stress in the parity test.
    /// </summary>
    private sealed class ParityDoc
    {
        // numeric DV
        internal long? num;
        // multi-valued sorted-numeric DV
        internal long[] snum;
        // binary DV + stored
        internal BytesRef binStored;
        // multi-valued sorted-set DV
        internal BytesRef[] set;
        // single 1-D long point
        internal long? lpoint;
        // indexed StringField for term queries
        internal BytesRef tag;
        // float vector
        internal float[] vec;
    }

    private static ParityDoc RandomParityDoc(Random r)
    {
        ParityDoc d = new ParityDoc();
        if (r.NextFloat() < 0.7F)
            d.num = (long)(r.NextInt(1000));
        if (r.NextFloat() < 0.5F)
        {
            int n = TestUtil.NextInt(r, 1, 3);
            d.snum = new long[n];
            for (int i = 0; i < n; i++)
                d.snum[i] = (long)(r.NextInt(1000));
            DummyArrays.Sort(d.snum);
        }

        if (r.NextFloat() < 0.6F)
        {
            d.binStored = NewBytesRef("b" + r.NextInt(50));
        }

        if (r.NextFloat() < 0.5F)
        {
            int n = TestUtil.NextInt(r, 1, 3);
            SortedSet<string> uniq = new SortedSet<string>(StringComparer.Ordinal);
            while (uniq.Count < n)
                uniq.Add("s" + r.NextInt(20));
            d.set = uniq.Select((s) => NewBytesRef(s)).ToArray();
        }

        if (r.NextFloat() < 0.6F)
            d.lpoint = (long)(r.NextInt(10000));
        if (r.NextFloat() < 0.7F)
            d.tag = NewBytesRef("tag" + r.NextInt(15));
        if (r.NextFloat() < 0.5F)
        {
            d.vec = new float[]
            {
                r.NextFloat(),
                r.NextFloat()
            };
        }

        return d;
    }

    private static void BuildDocByDocIndex(Lucene.Store.Directory dir, ParityDoc[] docs)
    {
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
        {
            foreach (ParityDoc d in docs)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                if (d.num != null)
                    doc.Add(new NumericDocValuesField("num", d.num.Value));
                if (d.snum != null)
                {
                    foreach (long v in d.snum)
                        doc.Add(new SortedNumericDocValuesField("snum", v));
                }

                if (d.binStored != null)
                {
                    doc.Add(new BinaryDocValuesField("bin_stored", d.binStored));
                    doc.Add(new StoredField("bin_stored", d.binStored));
                }

                if (d.set != null)
                {
                    foreach (BytesRef v in d.set)
                        doc.Add(new SortedSetDocValuesField("set", v));
                }

                if (d.lpoint != null)
                    doc.Add(new LongPoint("lpoint", d.lpoint.Value));
                if (d.tag != null)
                    doc.Add(new StringField("tag", d.tag, Field.Store.NO));
                if (d.vec != null)
                    doc.Add(new KnnFloatVectorField("vec", d.vec));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
        }
    }

    /// <summary>
    /// Builds an index by partitioning the docs into random-sized batches and feeding each batch
    /// through addBatch. Every per-batch column carries only the batch-local docs that actually have a
    /// value for that field; columns absent from a batch (no doc has a value) are simply not included.
    /// </summary>
    private static void BuildBatchIndex(Lucene.Store.Directory dir, ParityDoc[] docs, Random r)
    {
        // Partition into 1..min(4, numDocs) contiguous batches.
        int numBatches = TestUtil.NextInt(r, 1, Math.Min(4, Math.Max(1, docs.Length)));
        int[] starts = new int[numBatches + 1];
        starts[0] = 0;
        starts[numBatches] = docs.Length;
        for (int i = 1; i < numBatches; i++)
        {
            starts[i] = TestUtil.NextInt(r, starts[i - 1] + 1, docs.Length - (numBatches - i));
        }

        // Field types used on the batch path.
        FieldType binStoredType = new FieldType();
        binStoredType.SetDocValuesType(DocValuesType.BINARY);
        binStoredType.SetStored(true);
        binStoredType.Freeze();
        FieldType lpointType = new FieldType();
        lpointType.SetDimensions(1, sizeof(long) );
        lpointType.Freeze();
        FieldType tagType = StringField.TYPE_NOT_STORED;
        FieldType vecType = new FieldType();
        vecType.SetVectorAttributes(2, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN);
        vecType.Freeze();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
        {
            for (int bi = 0; bi < numBatches; bi++)
            {
                int from = starts[bi];
                int toExcl = starts[bi + 1];
                int batchSize = toExcl - from;
                IList<Column> cols = new List<Column>();
                // num: single-valued NUMERIC
                AddLongTupleColumn(cols, "num", NumericDocValuesField.TYPE, docs, from, toExcl, ((d) => d.num));
                // snum: multi-valued SORTED_NUMERIC
                AddLongMultiColumn(cols, "snum", SortedNumericDocValuesField.TYPE, docs, from, toExcl, ((d) => d.snum));
                // bin_stored: BINARY DV + stored
                AddBinaryTupleColumn(cols, "bin_stored", binStoredType, docs, from, toExcl, ((d) => d.binStored));
                // set: multi-valued SORTED_SET
                AddBinaryMultiColumn(cols, "set", SortedSetDocValuesField.TYPE, docs, from, toExcl, ((d) => d.set));
                // lpoint: 1-D long point
                AddLongTupleColumn(cols, "lpoint", lpointType, LongColumn.NumericKindEnum.LONG, docs, from, toExcl, ((d) => d.lpoint));
                // tag: indexed StringField
                AddBinaryTupleColumn(cols, "tag", tagType, docs, from, toExcl, ((d) => d.tag));
                // vec: float vectors (dense when every doc in the batch has one)
                AddFloatVectorColumn(cols, "vec", vecType, docs, from, toExcl);
                w.AddBatch(new AnonymousColumnBatch(batchSize, cols));
            }

            w.ForceMerge(1);
        }
    }

    private sealed class AnonymousColumnBatch : Lucene.Document.Column.ColumnBatch
    {
        private readonly int batchSize;
        private readonly IList<Column> cols;

        public AnonymousColumnBatch(int batchSize, IList<Column> cols)
        {
            this.batchSize = batchSize;
            this.cols = cols;
        }

        public override int NumDocs()
        {
            return batchSize;
        }

        public override IEnumerable<Column> Columns()
        {
            return cols;
        }
    }

    private delegate T DocFn<T>(ParityDoc d);

    private static void AddLongTupleColumn(IList<Column> cols, string name, IndexableFieldType type, ParityDoc[] docs, int from, int toExcl, DocFn<long?> getter)
    {
        AddLongTupleColumn(cols, name, type, LongColumn.NumericKindEnum.LONG, docs, from, toExcl, getter);
    }

    private static void AddLongTupleColumn(IList<Column> cols, string name, IndexableFieldType type, LongColumn.NumericKindEnum kind, ParityDoc[] docs, int from, int toExcl, DocFn<long?> getter)
    {
        int n = 0;
        for (int i = from; i < toExcl; i++)
            if (getter(docs[i]) != null)
                n++;
        if (n == 0)
            return;
        int[] docIds = new int[n];
        long[] values = new long[n];
        int p = 0;
        for (int i = from; i < toExcl; i++)
        {
            long? v = getter(docs[i]);
            if (v != null)
            {
                docIds[p] = i - from;
                values[p] = v.Value;
                p++;
            }
        }

        cols.Add(new ArrayLongColumn(name, type, kind, docIds, values));
    }

    private static void AddLongMultiColumn(IList<Column> cols, string name, IndexableFieldType type, ParityDoc[] docs, int from, int toExcl, DocFn<long[]> getter)
    {
        int n = 0;
        for (int i = from; i < toExcl; i++)
        {
            long[] v = getter(docs[i]);
            if (v != null)
                n += v.Length;
        }

        if (n == 0)
            return;
        int[] docIds = new int[n];
        long[] values = new long[n];
        int p = 0;
        for (int i = from; i < toExcl; i++)
        {
            long[] v = getter(docs[i]);
            if (v != null)
            {
                foreach (long x in v)
                {
                    docIds[p] = i - from;
                    values[p] = x;
                    p++;
                }
            }
        }

        cols.Add(new ArrayLongColumn(name, type, docIds, values));
    }

    private static void AddBinaryTupleColumn(IList<Column> cols, string name, IndexableFieldType type, ParityDoc[] docs, int from, int toExcl, DocFn<BytesRef> getter)
    {
        int n = 0;
        for (int i = from; i < toExcl; i++)
            if (getter(docs[i]) != null)
                n++;
        if (n == 0)
            return;
        int[] docIds = new int[n];
        BytesRef[] values = new BytesRef[n];
        int p = 0;
        for (int i = from; i < toExcl; i++)
        {
            BytesRef v = getter(docs[i]);
            if (v != null)
            {
                docIds[p] = i - from;
                values[p] = v;
                p++;
            }
        }

        cols.Add(new ArrayBinaryColumn(name, type, docIds, values));
    }

    private static void AddBinaryMultiColumn(IList<Column> cols, string name, IndexableFieldType type, ParityDoc[] docs, int from, int toExcl, DocFn<BytesRef[]> getter)
    {
        int n = 0;
        for (int i = from; i < toExcl; i++)
        {
            BytesRef[] v = getter(docs[i]);
            if (v != null)
                n += v.Length;
        }

        if (n == 0)
            return;
        int[] docIds = new int[n];
        BytesRef[] values = new BytesRef[n];
        int p = 0;
        for (int i = from; i < toExcl; i++)
        {
            BytesRef[] v = getter(docs[i]);
            if (v != null)
            {
                foreach (BytesRef x in v)
                {
                    docIds[p] = i - from;
                    values[p] = x;
                    p++;
                }
            }
        }

        cols.Add(new ArrayBinaryColumn(name, type, docIds, values));
    }

    private static void AddFloatVectorColumn(IList<Column> cols, string name, IndexableFieldType type, ParityDoc[] docs, int from, int toExcl)
    {
        int n = 0;
        for (int i = from; i < toExcl; i++)
            if (docs[i].vec != null)
                n++;
        if (n == 0)
            return;
        if (n == toExcl - from)
        {
            float[][] values1 = new float[n][];
            for (int i = from; i < toExcl; i++)
            {
                values1[i - from] = docs[i].vec;
            }

            cols.Add(new ArrayDenseFloatVectorColumn(name, type, values1));
            return;
        }

        int[] docIds = new int[n];
        float[][] values = new float[n][];
        int p = 0;
        for (int i = from; i < toExcl; i++)
        {
            if (docs[i].vec != null)
            {
                docIds[p] = i - from;
                values[p] = docs[i].vec;
                p++;
            }
        }

        cols.Add(new ArrayFloatVectorColumn(name, type, docIds, values));
    }

    public virtual void TestRandomizedParityVsDocByDoc()
    {
        Random r = Random();
        int numDocs = TestUtil.NextInt(r, 30, 80);
        ParityDoc[] docs = new ParityDoc[numDocs];
        for (int i = 0; i < numDocs; i++)
        {
            docs[i] = RandomParityDoc(r);
        }

        if (r.NextBoolean())
        {
            // every doc has a vector, so each batch indexes "vec" through a dense column
            foreach (ParityDoc d in docs)
            {
                if (d.vec == null)
                {
                    d.vec = new float[] { r.NextFloat(), r.NextFloat() };
                }
            }
        }

        Lucene.Store.Directory batchDir = NewDirectory();
        Lucene.Store.Directory docDir = NewDirectory();
        BuildBatchIndex(batchDir, docs, r);
        BuildDocByDocIndex(docDir, docs);
        using (Lucene.Index.DirectoryReader bR = DirectoryReader.Open(batchDir))
        using (Lucene.Index.DirectoryReader dR = DirectoryReader.Open(docDir))
        {
            LeafReader bL = GetOnlyLeafReader(bR);
            LeafReader dL = GetOnlyLeafReader(dR);
            AssertEquals("maxDoc", dL.MaxDoc(), bL.MaxDoc());
            AssertEquals("numDocs", dL.NumDocs(), bL.NumDocs());
            AssertEquals(numDocs, bL.MaxDoc());
            // Numeric DV
            AssertNumericDocValuesEqual(dL.GetNumericDocValues("num"), bL.GetNumericDocValues("num"));
            // Sorted Numeric DV
            AssertSortedNumericDocValuesEqual(dL.GetSortedNumericDocValues("snum"), bL.GetSortedNumericDocValues("snum"));
            // Binary DV (paired with stored)
            AssertBinaryDocValuesEqual(dL.GetBinaryDocValues("bin_stored"), bL.GetBinaryDocValues("bin_stored"));
            // Sorted Set DV
            AssertSortedSetDocValuesEqual(dL.GetSortedSetDocValues("set"), bL.GetSortedSetDocValues("set"));
            // Stored fields per doc
            StoredFields bSF = bL.StoredFields();
            StoredFields dSF = dL.StoredFields();
            for (int i = 0; i < numDocs; i++)
            {
                BytesRef expected = docs[i].binStored;
                IndexableField dF = dSF.Document(i).GetField("bin_stored");
                IndexableField bF = bSF.Document(i).GetField("bin_stored");
                if (expected == null)
                {
                    AssertNull("doc " + i + " bin_stored doc-path", dF);
                    AssertNull("doc " + i + " bin_stored batch-path", bF);
                }
                else
                {
                    AssertEquals(expected, dF.BinaryValue());
                    AssertEquals(expected, bF.BinaryValue());
                }
            }

            // Point query parity
            IndexSearcher dS = new IndexSearcher(dR);
            IndexSearcher bS = new IndexSearcher(bR);
            foreach (long pq in new long[]
            {
                0L,
                100L,
                5000L,
                9999L
            }

            )
            {
                AssertEquals("lpoint exact " + pq, dS.Count(LongPoint.NewExactQuery("lpoint", pq)), bS.Count(LongPoint.NewExactQuery("lpoint", pq)));
            }

            AssertEquals("lpoint range", dS.Count(LongPoint.NewRangeQuery("lpoint", 0L, 9999L)), bS.Count(LongPoint.NewRangeQuery("lpoint", 0L, 9999L)));
            // Term query parity for the inverted "tag" field.
            for (int i = 0; i < 15; i++)
            {
                Term t = new Term("tag", "tag" + i);
                AssertEquals("tag " + t, dS.Count(new TermQuery(t)), bS.Count(new TermQuery(t)));
            }

            // Vector parity per doc (codec may reorder storage; iterate by doc-id).
            FloatVectorValues dV = dL.GetFloatVectorValues("vec");
            FloatVectorValues bV = bL.GetFloatVectorValues("vec");
            AssertVectorsEqual(dV, bV, docs);
        }

        batchDir.Dispose();
        docDir.Dispose();
    }

    private static void AssertNumericDocValuesEqual(NumericDocValues a, NumericDocValues b)
    {
        if (a == null && b == null)
            return;
        AssertNotNull(a);
        AssertNotNull(b);
        int da, db;
        while ((da = a.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            db = b.NextDoc();
            AssertEquals(da, db);
            AssertEquals("num docID " + da, a.LongValue(), b.LongValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, b.NextDoc());
    }

    private static void AssertSortedNumericDocValuesEqual(SortedNumericDocValues a, SortedNumericDocValues b)
    {
        if (a == null && b == null)
            return;
        AssertNotNull(a);
        AssertNotNull(b);
        int da, db;
        while ((da = a.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            db = b.NextDoc();
            AssertEquals(da, db);
            int ca = a.DocValueCount();
            AssertEquals("snum count docID " + da, ca, b.DocValueCount());
            for (int i = 0; i < ca; i++)
            {
                AssertEquals("snum value docID " + da, a.NextValue(), b.NextValue());
            }
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, b.NextDoc());
    }

    private static void AssertBinaryDocValuesEqual(BinaryDocValues a, BinaryDocValues b)
    {
        if (a == null && b == null)
            return;
        AssertNotNull(a);
        AssertNotNull(b);
        int da, db;
        while ((da = a.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            db = b.NextDoc();
            AssertEquals(da, db);
            AssertEquals("bin docID " + da, a.BinaryValue(), b.BinaryValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, b.NextDoc());
    }

    private static void AssertSortedSetDocValuesEqual(SortedSetDocValues a, SortedSetDocValues b)
    {
        if (a == null && b == null)
            return;
        AssertNotNull(a);
        AssertNotNull(b);
        int da, db;
        while ((da = a.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            db = b.NextDoc();
            AssertEquals(da, db);
            int ca = a.DocValueCount();
            AssertEquals("set count docID " + da, ca, b.DocValueCount());
            for (int i = 0; i < ca; i++)
            {
                AssertEquals("set value docID " + da, a.LookupOrd(a.NextOrd()), b.LookupOrd(b.NextOrd()));
            }
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, b.NextDoc());
    }

    private static void AssertVectorsEqual(FloatVectorValues dV, FloatVectorValues bV, ParityDoc[] docs)
    {
        if (dV == null && bV == null)
            return;
        AssertNotNull(dV);
        AssertNotNull(bV);
        KnnVectorValues.DocIndexIterator dIt = dV.GetEnumerator();
        KnnVectorValues.DocIndexIterator bIt = bV.GetEnumerator();
        int nDoc;
        while ((nDoc = dIt.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
        {
            AssertEquals(nDoc, bIt.NextDoc());
            float[] expected = docs[nDoc].vec;
            AssertNotNull("expected vector at doc " + nDoc, expected);
            AssertArrayEquals(expected, dV.VectorValue(dIt.Index()), 0F);
            AssertArrayEquals(expected, bV.VectorValue(bIt.Index()), 0F);
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, bIt.NextDoc());
    }

    public virtual void TestDuplicateColumnNameRejected()
    {
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            int[] ids = new[]
            {
                0,
                1
            };
            long[] vals = new[]
            {
                1L,
                2L
            };
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(2, new ArrayLongColumn("field", NumericDocValuesField.TYPE, ids, vals), new ArrayLongColumn("field", NumericDocValuesField.TYPE, ids, vals)))));
            AssertTrue(e.GetMessage(), e.GetMessage().Contains("field"));
            // Writer still usable after validation failure.
            w.AddBatch(SimpleBatch(1, new ArrayLongColumn("v", NumericDocValuesField.TYPE, new int[] { 0 }, new long[] { 7 })));
            w.ForceMerge(1);
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
            // After forceMerge, fully-deleted segments are pruned; only the recovery doc remains.
            AssertEquals(1, r.NumDocs());
            LeafReader leaf = GetOnlyLeafReader(r);
            NumericDocValues dv = leaf.GetNumericDocValues("v");
            AssertNotNull(dv);
            AssertTrue(dv.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
            AssertEquals(7, dv.LongValue());
            r.Dispose();
        }

        dir.Dispose();
    }

    public virtual void TestSameFieldNameAcrossBatchesAllowed()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // Pin a stable IWC so randomized small buffers / merge policies cannot reorder
        // this test asserts doc-id ordering.
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
        {
            w.AddBatch(SimpleBatch(1, new ArrayLongColumn("f", NumericDocValuesField.TYPE, new int[] { 0 }, new long[] { 1L })));
            w.AddBatch(SimpleBatch(1, new ArrayLongColumn("f", NumericDocValuesField.TYPE, new int[] { 0 }, new long[] { 2L })));
            w.ForceMerge(1);
            using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(w))
            {
                LeafReader leaf = GetOnlyLeafReader(r);
                NumericDocValues dv = leaf.GetNumericDocValues("f");
                AssertNotNull(dv);
                AssertEquals(0, dv.NextDoc());
                AssertEquals(1L, dv.LongValue());
                AssertEquals(1, dv.NextDoc());
                AssertEquals(2L, dv.LongValue());
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
            }
        }

        dir.Dispose();
    }

    public virtual void TestUpdateDocumentsByTerm()
    {
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            FieldType idType = new FieldType(StringField.TYPE_NOT_STORED);
            idType.Freeze();
            BytesRef[] ids12 = new BytesRef[] { NewBytesRef("1"), NewBytesRef("2") };
            BytesRef[] ids3 = new BytesRef[] { NewBytesRef("3") };
            // Add initial batch with string id field (indexed for TermQuery)
            w.AddBatch(SimpleBatch(2, new ArrayBinaryColumn("id", idType, new int[] { 0, 1 }, ids12), new ArrayLongColumn("value", NumericDocValuesField.TYPE, new int[] { 0, 1 }, new long[] { 100, 200 })));
            // Update documents where id="1": delete and add new batch
            w.UpdateDocuments(new Term("id", "1"), SimpleBatch(1, new ArrayBinaryColumn("id", idType, new int[] { 0 }, ids3), new ArrayLongColumn("value", NumericDocValuesField.TYPE, new int[] { 0 }, new long[] { 300 })));
            w.ForceMerge(1);
            using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(w))
            {
                IndexSearcher s = new IndexSearcher(r);
                // Old doc with id="1" should be deleted
                AssertEquals(0, s.Count(new TermQuery(new Term("id", "1"))));
                // New doc with id="3" should exist
                AssertEquals(1, s.Count(new TermQuery(new Term("id", "3"))));
                // Doc with id="2" should still exist
                AssertEquals(1, s.Count(new TermQuery(new Term("id", "2"))));
                // Should have 2 live docs: value=200 and value=300
                AssertEquals(2, r.NumDocs());
                LeafReader leaf = GetOnlyLeafReader(r);
                NumericDocValues valueDv = leaf.GetNumericDocValues("value");
                AssertNotNull(valueDv);
                List<long> values = new List<long>();
                while (valueDv.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    values.Add(valueDv.LongValue());
                }

                values.Sort();
                AssertEquals(2, values.Count);
                AssertEquals(200L, values[0]);
                AssertEquals(300L, values[1]);
            }
        }

        dir.Dispose();
    }

    public virtual void TestUpdateDocumentsByQuery()
    {
        Lucene.Store.Directory dir = NewDirectory();
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
        {
            FieldType idType = new FieldType(StringField.TYPE_NOT_STORED);
            idType.Freeze();
            BytesRef[] ids12 = new BytesRef[] { NewBytesRef("1"), NewBytesRef("2") };
            BytesRef[] ids3 = new BytesRef[] { NewBytesRef("3") };
            // Add initial batch with string id field (indexed for TermQuery)
            w.AddBatch(SimpleBatch(2, new ArrayBinaryColumn("id", idType, new int[] { 0, 1 }, ids12), new ArrayLongColumn("value", NumericDocValuesField.TYPE, new int[] { 0, 1 }, new long[] { 100, 200 })));
            // Update documents where id="2" using a Query: delete and add new batch
            w.UpdateDocuments(new TermQuery(new Term("id", "2")), SimpleBatch(1, new ArrayBinaryColumn("id", idType, new int[] { 0 }, ids3), new ArrayLongColumn("value", NumericDocValuesField.TYPE, new int[] { 0 }, new long[] { 300 })));
            w.ForceMerge(1);
            using (Lucene.Index.DirectoryReader r = DirectoryReader.Open(w))
            {
                IndexSearcher s = new IndexSearcher(r);
                // Old doc with id="2" should be deleted
                AssertEquals(0, s.Count(new TermQuery(new Term("id", "2"))));
                // New doc with id="3" should exist
                AssertEquals(1, s.Count(new TermQuery(new Term("id", "3"))));
                // Doc with id="1" should still exist
                AssertEquals(1, s.Count(new TermQuery(new Term("id", "1"))));
                AssertEquals(2, r.NumDocs());
            }
        }

        dir.Dispose();
    }
}
