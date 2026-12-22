using static Lucene.Document.Column.ColumnBatchTestUtil;
using Lucene.Document;
using Lucene.Index;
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

namespace Lucene.Document.Column;
public class TestColumnBatchMultiColumnField : LuceneTestCase
{
    /// <summary>
    /// Returns a frozen {@link FieldType} for an untokenized inverted-only field.
    /// </summary>
    private static FieldType InvertedType()
    {
        FieldType type = new FieldType();
        type.SetIndexOptions(IndexOptions.DOCS);
        type.SetTokenized(false);
        type.SetOmitNorms(true);
        type.Freeze();
        return type;
    }

    /// <summary>
    /// Returns a frozen {@link FieldType} for a stored-only (non-indexed) field.
    /// </summary>
    private static FieldType StoredBinaryType()
    {
        FieldType type = new FieldType();
        type.SetStored(true);
        type.Freeze();
        return type;
    }

    private Lucene.Index.IndexWriterConfig StableIwc()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random())).SetMergePolicy(new TieredMergePolicy());
        iwc.SetRAMBufferSizeMB(16);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        return iwc;
    }

    public virtual void TestComposeStoredAndInverted()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        BytesRef[] stored = new[]
        {
            NewBytesRef("Hello World"),
            NewBytesRef("Goodbye World")
        };
        // Index the lower-cased tokens so the stored and indexed representations differ.
        BytesRef[] indexed = new[]
        {
            NewBytesRef("hello"),
            NewBytesRef("goodbye")
        };
        w.AddBatch(SimpleBatch(2, new ArrayBinaryColumn("body", StoredBinaryType(), new int[] { 0, 1 }, stored), new ArrayBinaryColumn("body", InvertedType(), new int[] { 0, 1 }, indexed)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher s = new IndexSearcher(r);
        // Inverted postings come from the inverted column.
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "hello"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "goodbye"))));
        // The upper-cased original is not indexed.
        AssertEquals(0, s.Count(new TermQuery(new Term("body", "Hello"))));
        // Stored values come from the stored column.
        StoredFields storedFields = leaf.StoredFields();
        AssertEquals(stored[0], storedFields.Document(0).GetField("body").BinaryValue());
        AssertEquals(stored[1], storedFields.Document(1).GetField("body").BinaryValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestComposeDocValuesAndInverted()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        BytesRef[] tokens = new[]
        {
            NewBytesRef("alpha"),
            NewBytesRef("beta")
        };
        w.AddBatch(SimpleBatch(2, new ArrayLongColumn("x", NumericDocValuesField.TYPE, new int[] { 0, 1 }, new long[] { 42L, 99L }), new ArrayBinaryColumn("x", InvertedType(), new int[] { 0, 1 }, tokens)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher s = new IndexSearcher(r);
        // Inverted postings come from the binary column.
        AssertEquals(1, s.Count(new TermQuery(new Term("x", "alpha"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("x", "beta"))));
        // Numeric doc values come from the long column.
        NumericDocValues dv = leaf.GetNumericDocValues("x");
        AssertNotNull(dv);
        AssertEquals(0, dv.NextDoc());
        AssertEquals(42L, dv.LongValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(99L, dv.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestComposeOrderIndependent()
    {
        BytesRef stored = NewBytesRef("Hello World");
        BytesRef indexed = NewBytesRef("hello");
        Lucene.Store.Directory storedFirst = IndexComposedBinaryColumns(true, stored, indexed);
        Lucene.Store.Directory invertedFirst = IndexComposedBinaryColumns(false, stored, indexed);
        foreach (Lucene.Store.Directory d in new Lucene.Store.Directory[]
        {
            storedFirst,
            invertedFirst
        }

        )
        {
            Lucene.Index.DirectoryReader r = DirectoryReader.Open(d);
            LeafReader leaf = GetOnlyLeafReader(r);
            IndexSearcher s = new IndexSearcher(r);
            AssertEquals(1, s.Count(new TermQuery(new Term("body", "hello"))));
            AssertEquals(0, s.Count(new TermQuery(new Term("body", "Hello"))));
            AssertEquals(stored, leaf.StoredFields().Document(0).GetField("body").BinaryValue());
            r.Dispose();
            d.Dispose();
        }
    }

    private Lucene.Store.Directory IndexComposedBinaryColumns(bool storedFirst, BytesRef stored, BytesRef indexed)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Column storedCol = new ArrayBinaryColumn("body", StoredBinaryType(), new int[] { 0 }, new BytesRef[] { stored });
        Column invertedCol = new ArrayBinaryColumn("body", InvertedType(), new int[] { 0 }, new BytesRef[] { indexed });
        w.AddBatch(storedFirst ? SimpleBatch(1, storedCol, invertedCol) : SimpleBatch(1, invertedCol, storedCol));
        w.Dispose();
        return dir;
    }

    public virtual void TestComposeDocValuesAndPoints()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FieldType pointType = new FieldType();
        pointType.SetDimensions(1, sizeof(int));
        pointType.Freeze();
        w.AddBatch(SimpleBatch(2, new ArrayLongColumn("n", NumericDocValuesField.TYPE, new int[] { 0, 1 }, new long[] { 7L, 8L }), new ArrayLongColumn("n", pointType, LongColumn.NumericKindEnum.INT, new int[] { 0, 1 }, new long[] { 7L, 8L })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher s = new IndexSearcher(r);
        // Points come from the point column.
        AssertEquals(1, s.Count(IntPoint.NewExactQuery("n", 7)));
        AssertEquals(2, s.Count(IntPoint.NewRangeQuery("n", 7, 8)));
        // NUMERIC doc values come from the doc-values column.
        NumericDocValues dv = leaf.GetNumericDocValues("n");
        AssertNotNull(dv);
        AssertEquals(0, dv.NextDoc());
        AssertEquals(7L, dv.LongValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(8L, dv.LongValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestComposeDocValuesAndVector()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        float[][] vectors = new[]
        {
            new[]
            {
                1F,
                2F
            },
            new[]
            {
                3F,
                4F
            }
        };
        w.AddBatch(SimpleBatch(2, new ArrayLongColumn("v", NumericDocValuesField.TYPE, new int[] { 0, 1 }, new long[] { 11L, 22L }), new ArrayFloatVectorColumn("v", vectorType, new int[] { 0, 1 }, vectors)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues dv = leaf.GetNumericDocValues("v");
        AssertNotNull(dv);
        AssertEquals(0, dv.NextDoc());
        AssertEquals(11L, dv.LongValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(22L, dv.LongValue());
        FloatVectorValues fvv = leaf.GetFloatVectorValues("v");
        AssertNotNull(fvv);
        KnnVectorValues.DocIndexIterator it = fvv.GetEnumerator();
        for (int i = 0; i < 2; i++)
        {
            AssertEquals(i, it.NextDoc());
            AssertArrayEquals(vectors[i], fvv.VectorValue(it.Index()), 0F);
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, it.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestComposeSparseDisjointDocIds()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        w.AddBatch(SimpleBatch(2, new ArrayBinaryColumn("body", StoredBinaryType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("kept") }), new ArrayBinaryColumn("body", InvertedType(), new int[] { 1 }, new BytesRef[] { NewBytesRef("token") })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher s = new IndexSearcher(r);
        // The token is indexed on doc 1 only.
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "token"))));
        StoredFields storedFields = leaf.StoredFields();
        // doc 0 carries the stored value; doc 1 has no stored "body".
        AssertEquals(NewBytesRef("kept"), storedFields.Document(0).GetField("body").BinaryValue());
        AssertNull(storedFields.Document(1).GetField("body"));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestComposeAcrossBatches()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, StableIwc());
        w.AddBatch(SimpleBatch(1, new ArrayBinaryColumn("body", StoredBinaryType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("Hello") }), new ArrayBinaryColumn("body", InvertedType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("hello") })));
        w.AddBatch(SimpleBatch(1, new ArrayBinaryColumn("body", StoredBinaryType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("World") }), new ArrayBinaryColumn("body", InvertedType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("world") })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "hello"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "world"))));
        StoredFields storedFields = leaf.StoredFields();
        AssertEquals(NewBytesRef("Hello"), storedFields.Document(0).GetField("body").BinaryValue());
        AssertEquals(NewBytesRef("World"), storedFields.Document(1).GetField("body").BinaryValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestComposeMixedWithAddDocument()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, StableIwc());
        // A field type that is both stored and inverted, matching the merged schema produced by
        // composing storedBinaryType() + invertedType() in a batch.
        FieldType combined = new FieldType();
        combined.SetStored(true);
        combined.SetIndexOptions(IndexOptions.DOCS);
        combined.SetTokenized(false);
        combined.SetOmitNorms(true);
        combined.Freeze();
        // doc 0 via addDocument establishes the FieldInfo (and the frozen-field fast path).
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new Lucene.Document.Field("body", "alpha", combined));
        w.AddDocument(doc);
        // doc 1 via a composed batch for the same field name, in the same segment.
        w.AddBatch(SimpleBatch(1, new ArrayBinaryColumn("body", StoredBinaryType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("Beta") }), new ArrayBinaryColumn("body", InvertedType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("beta") })));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher s = new IndexSearcher(r);
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "alpha"))));
        AssertEquals(1, s.Count(new TermQuery(new Term("body", "beta"))));
        StoredFields storedFields = leaf.StoredFields();
        AssertEquals("alpha", storedFields.Document(0).GetField("body").StringValue());
        AssertEquals(NewBytesRef("Beta"), storedFields.Document(1).GetField("body").BinaryValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRejectsDuplicateInversionFeature()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayBinaryColumn("body", InvertedType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("a") }), new ArrayBinaryColumn("body", InvertedType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("b") })))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRejectsDuplicateStoredFeature()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayBinaryColumn("body", StoredBinaryType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("a") }), new ArrayBinaryColumn("body", StoredBinaryType(), new int[] { 0 }, new BytesRef[] { NewBytesRef("b") })))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRejectsDuplicateDocValuesFeature()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayLongColumn("x", NumericDocValuesField.TYPE, new int[] { 0 }, new long[] { 1L }), new ArrayLongColumn("x", NumericDocValuesField.TYPE, new int[] { 0 }, new long[] { 2L })))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRejectsDuplicatePointsFeature()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FieldType pointType = new FieldType();
        pointType.SetDimensions(1, sizeof(int));
        pointType.Freeze();
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayLongColumn("p", pointType, LongColumn.NumericKindEnum.INT, new int[] { 0 }, new long[] { 1L }), new ArrayLongColumn("p", pointType, LongColumn.NumericKindEnum.INT, new int[] { 0 }, new long[] { 2L })))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRejectsDuplicateVectorFeature()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        FieldType vectorType = FloatVectorType(2, VectorSimilarityFunction.EUCLIDEAN);
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayFloatVectorColumn("v", vectorType, new int[] { 0 }, new float[][] { new[] { 1F, 2F } }), new ArrayFloatVectorColumn("v", vectorType, new int[] { 0 }, new float[][] { new[] { 3F, 4F } })))));
        w.Dispose();
        dir.Dispose();
    }
}