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
public class TestColumnBatchBinaryColumn : LuceneTestCase
{
    public virtual void TestBinaryDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        BytesRef[] values = new[]
        {
            NewBytesRef("aaa"),
            NewBytesRef("bbb"),
            NewBytesRef("ccc")
        };
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("binary", BinaryDocValuesField.TYPE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        BinaryDocValues dv = leaf.GetBinaryDocValues("binary");
        for (int i = 0; i < values.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.BinaryValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        BytesRef[] values = new[]
        {
            NewBytesRef("x"),
            NewBytesRef("y"),
            NewBytesRef("x")
        };
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("sorted", SortedDocValuesField.TYPE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedDocValues dv = leaf.GetSortedDocValues("sorted");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(NewBytesRef("x"), dv.LookupOrd(dv.OrdValue()));
        AssertEquals(1, dv.NextDoc());
        AssertEquals(NewBytesRef("y"), dv.LookupOrd(dv.OrdValue()));
        AssertEquals(2, dv.NextDoc());
        AssertEquals(NewBytesRef("x"), dv.LookupOrd(dv.OrdValue()));
        // "x" and "y" should share ord space
        AssertEquals(2, dv.GetValueCount());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedSetDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Doc 0 has two values, doc 1 has one value
        int[] docIds = new[]
        {
            0,
            0,
            1
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("a"),
            NewBytesRef("b"),
            NewBytesRef("a")
        };
        w.AddBatch(SimpleBatch(2, new ArrayBinaryColumn("sortedSet", SortedSetDocValuesField.TYPE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedSetDocValues dv = leaf.GetSortedSetDocValues("sortedSet");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(2, dv.DocValueCount());
        AssertEquals(NewBytesRef("a"), dv.LookupOrd(dv.NextOrd()));
        AssertEquals(NewBytesRef("b"), dv.LookupOrd(dv.NextOrd()));
        AssertEquals(1, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(NewBytesRef("a"), dv.LookupOrd(dv.NextOrd()));
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredBinaryColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // stored + SORTED doc values
        FieldType storedSortedType = new FieldType();
        storedSortedType.SetStored(true);
        storedSortedType.SetDocValuesType(DocValuesType.SORTED);
        storedSortedType.Freeze();
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("aaa"),
            NewBytesRef("bbb"),
            NewBytesRef("ccc")
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("val", storedSortedType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        // Verify stored fields
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < 3; i++)
        {
            Lucene.Document.Document doc = storedFields.Document(i);
            AssertEquals(values[i], doc.GetField("val").BinaryValue());
        }

        // Verify doc values
        SortedDocValues dv = leaf.GetSortedDocValues("val");
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LookupOrd(dv.OrdValue()));
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvertedColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // StringField-like: DOCS, omitNorms, non-tokenized
        FieldType stringType = new FieldType();
        stringType.SetIndexOptions(IndexOptions.DOCS);
        stringType.SetOmitNorms(true);
        stringType.SetTokenized(false);
        stringType.Freeze();
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("alpha"),
            NewBytesRef("beta"),
            NewBytesRef("alpha")
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("tag", stringType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(2, searcher.Count(new TermQuery(new Term("tag", "alpha"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("tag", "beta"))));
        AssertEquals(0, searcher.Count(new TermQuery(new Term("tag", "gamma"))));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvertedWithDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Inverted + SORTED doc values (like a StringField with doc values)
        FieldType invertedDvType = new FieldType();
        invertedDvType.SetIndexOptions(IndexOptions.DOCS);
        invertedDvType.SetOmitNorms(true);
        invertedDvType.SetTokenized(false);
        invertedDvType.SetDocValuesType(DocValuesType.SORTED);
        invertedDvType.Freeze();
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("x"),
            NewBytesRef("y"),
            NewBytesRef("x")
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("field", invertedDvType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        // Verify inverted index
        AssertEquals(2, searcher.Count(new TermQuery(new Term("field", "x"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("field", "y"))));
        // Verify doc values
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedDocValues dv = leaf.GetSortedDocValues("field");
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LookupOrd(dv.OrdValue()));
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvertedWithStored()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Inverted + stored (like StringField with Store.YES)
        FieldType invertedStoredType = new FieldType(StringField.TYPE_STORED);
        invertedStoredType.Freeze();
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("aaa"),
            NewBytesRef("bbb"),
            NewBytesRef("ccc")
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("field", invertedStoredType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        // Verify inverted index
        AssertEquals(1, searcher.Count(new TermQuery(new Term("field", "aaa"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("field", "bbb"))));
        // Verify stored fields
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < 3; i++)
        {
            Lucene.Document.Document doc = storedFields.Document(i);
            AssertEquals(values[i], doc.GetField("field").BinaryValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvertedWithStoredAndDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Inverted + stored + SORTED doc values
        FieldType allType = new FieldType();
        allType.SetIndexOptions(IndexOptions.DOCS);
        allType.SetOmitNorms(true);
        allType.SetTokenized(false);
        allType.SetStored(true);
        allType.SetDocValuesType(DocValuesType.SORTED);
        allType.Freeze();
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("x"),
            NewBytesRef("y"),
            NewBytesRef("z")
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("field", allType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher searcher = new IndexSearcher(r);
        // Verify inverted index
        AssertEquals(1, searcher.Count(new TermQuery(new Term("field", "x"))));
        // Verify stored fields
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(values[i], storedFields.Document(i).GetField("field").BinaryValue());
        }

        // Verify doc values
        SortedDocValues dv = leaf.GetSortedDocValues("field");
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LookupOrd(dv.OrdValue()));
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvertedSparse()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType stringType = new FieldType();
        stringType.SetIndexOptions(IndexOptions.DOCS);
        stringType.SetOmitNorms(true);
        stringType.SetTokenized(false);
        stringType.Freeze();
        // Only doc 1 out of 3 has a term
        int[] docIds = new[]
        {
            1
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("found")
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("tag", stringType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(new TermQuery(new Term("tag", "found"))));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestTokenizedColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        // TextField-like: tokenized, DOCS_AND_FREQS_AND_POSITIONS
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("quick brown fox"),
            NewBytesRef("lazy brown dog"),
            NewBytesRef("quick fox jumps")
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("text", TextField.TYPE_NOT_STORED, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        // Each word was tokenized — verify individual terms
        AssertEquals(2, searcher.Count(new TermQuery(new Term("text", "quick"))));
        AssertEquals(2, searcher.Count(new TermQuery(new Term("text", "brown"))));
        AssertEquals(2, searcher.Count(new TermQuery(new Term("text", "fox"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("text", "lazy"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("text", "dog"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("text", "jumps"))));
        AssertEquals(0, searcher.Count(new TermQuery(new Term("text", "missing"))));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestTokenizedWithStored()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, config);
        int[] docIds = new[]
        {
            0,
            1
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("hello world"),
            NewBytesRef("goodbye world")
        };
        w.AddBatch(SimpleBatch(2, new ArrayBinaryColumn("text", TextField.TYPE_STORED, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher searcher = new IndexSearcher(r);
        // Verify tokenized search
        AssertEquals(2, searcher.Count(new TermQuery(new Term("text", "world"))));
        AssertEquals(1, searcher.Count(new TermQuery(new Term("text", "hello"))));
        // Verify stored fields
        StoredFields storedFields = leaf.StoredFields();
        AssertEquals(values[0], storedFields.Document(0).GetField("text").BinaryValue());
        AssertEquals(values[1], storedFields.Document(1).GetField("text").BinaryValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredWithDocValuesAndPoints()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // stored + SORTED_NUMERIC DV + 4-byte points
        FieldType allType = new FieldType();
        allType.SetStored(true);
        allType.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        allType.SetDimensions(1, sizeof(int));
        allType.Freeze();
        int[] raw = new[]
        {
            10,
            20,
            30
        };
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        long[] values = new long[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = raw[i];
        }

        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("field", allType, LongColumn.NumericKindEnum.INT, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        // Verify stored fields — decoded as ints.
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(raw[i], storedFields.Document(i).GetField("field").NumericValue().IntValue());
        }

        // Verify doc values (raw int widened to long).
        SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("field");
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(raw[i], dv.NextValue());
        }

        // Verify points
        AssertEquals(3, leaf.GetPointValues("field").Size());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiValuedStoredWithDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // stored + SORTED_NUMERIC doc values (multi-valued)
        FieldType storedSortedNumericType = new FieldType();
        storedSortedNumericType.SetStored(true);
        storedSortedNumericType.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        storedSortedNumericType.Freeze();
        // Doc 0 has two values (10, 20), doc 1 has one value (30)
        int[] docIds = new[]
        {
            0,
            0,
            1
        };
        long[] values = new long[]
        {
            10,
            20,
            30
        };
        w.AddBatch(SimpleBatch(2, new ArrayLongColumn("val", storedSortedNumericType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        // Verify stored fields — each value occurrence is stored separately
        StoredFields storedFields = leaf.StoredFields();
        Lucene.Document.Document doc0 = storedFields.Document(0);
        AssertEquals(2, doc0.GetFields("val").Length);
        AssertEquals(10L, doc0.GetFields("val")[0].NumericValue().LongValue());
        AssertEquals(20L, doc0.GetFields("val")[1].NumericValue().LongValue());
        Lucene.Document.Document doc1 = storedFields.Document(1);
        AssertEquals(1, doc1.GetFields("val").Length);
        AssertEquals(30L, doc1.GetFields("val")[0].NumericValue().LongValue());
        // Verify doc values
        SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("val");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(2, dv.DocValueCount());
        AssertEquals(10, dv.NextValue());
        AssertEquals(20, dv.NextValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(30, dv.NextValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBinaryColumnNumericDVBadFixedSizeThrows()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Variable-size binary into NUMERIC DV should fail validation (fixedSize=-1).
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayBinaryColumn("val", NumericDocValuesField.TYPE, new int[] { 0 }, new BytesRef[] { NewBytesRef("x") })))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredTypeStringFromBinaryColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetStored(true);
        type.Freeze();
        string[] raw = new[]
        {
            "hello",
            "wörld",
            "🦜"
        };
        BytesRef[] values = new BytesRef[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = NewBytesRef(raw[i]);
        }

        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("val", type, new int[] { 0, 1, 2 }, values, StoredValue.Type.STRING)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(raw[i], storedFields.Document(i).GetField("val").StringValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredTypeDataInputRejected()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetStored(true);
        type.Freeze();
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayBinaryColumn("val", type, new int[] { 0 }, new BytesRef[] { NewBytesRef("x") }, StoredValue.Type.DATA_INPUT)))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBinaryColumnMultiDimPointsOnly()
    {
        // Plain BinaryColumn with 2-D int points (fixedSize = 2 * 4 = 8). Caller pre-packs bytes via
        // IntPoint.pack; the chain writes them to points unchanged.
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType pointType = new FieldType();
        pointType.SetDimensions(2, sizeof(int));
        pointType.Freeze();
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        BytesRef[] values = new[]
        {
            IntPoint.Pack(1, 10),
            IntPoint.Pack(2, 20),
            IntPoint.Pack(3, 30)
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("pt", pointType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(IntPoint.NewRangeQuery("pt", new int[] { 1, 10 }, new int[] { 1, 10 })));
        AssertEquals(3, searcher.Count(IntPoint.NewRangeQuery("pt", new int[] { 0, 0 }, new int[] { 10, 100 })));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBinaryColumnPointsOnlyArbitraryWidth()
    {
        // 3-D int points (12 bytes) via plain BinaryColumn — arbitrary widths are fine for the
        // opaque-bytes path since no numeric transform is applied.
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(3, sizeof(int));
        type.Freeze();
        int[][] raw = new[]
        {
            new[]
            {
                1,
                2,
                3
            },
            new[]
            {
                4,
                5,
                6
            },
            new[]
            {
                10,
                20,
                30
            }
        };
        BytesRef[] values = new BytesRef[raw.Length];
        int[] docIds = new int[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            docIds[i] = i;
            values[i] = IntPoint.Pack(raw[i]);
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayBinaryColumn("pt", type, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(IntPoint.NewRangeQuery("pt", new int[] { 1, 2, 3 }, new int[] { 1, 2, 3 })));
        AssertEquals(3, searcher.Count(IntPoint.NewRangeQuery("pt", new int[] { 0, 0, 0 }, new int[] { 100, 100, 100 })));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBinaryColumnSortedDVAndPoints()
    {
        // Plain BinaryColumn with SORTED DV + 1-D int point. Same BytesRef goes to both writers.
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(int));
        type.SetDocValuesType(DocValuesType.SORTED);
        type.Freeze();
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        BytesRef[] values = new[]
        {
            IntPoint.Pack(10),
            IntPoint.Pack(20),
            IntPoint.Pack(30)
        };
        w.AddBatch(SimpleBatch(3, new ArrayBinaryColumn("field", type, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedDocValues dv = leaf.GetSortedDocValues("field");
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LookupOrd(dv.OrdValue()));
        }

        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(IntPoint.NewExactQuery("field", 10)));
        AssertEquals(3, searcher.Count(IntPoint.NewRangeQuery("field", 10, 30)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Single SORTED_SET column whose tuple cursor emits multiple values per doc. Doc-ids repeat in
    /// non-decreasing order; values within a doc are deduplicated and ord-sorted by the writer.
    /// </summary>
    public virtual void TestMultiValuedBinaryAcrossDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // doc 0: {a, b}; doc 1: {c}; doc 2: {b, d, e}; doc 3: {a, e}
        int[] docIds = new[]
        {
            0,
            0,
            1,
            2,
            2,
            2,
            3,
            3
        };
        BytesRef[] values = new[]
        {
            NewBytesRef("a"),
            NewBytesRef("b"),
            NewBytesRef("c"),
            NewBytesRef("b"),
            NewBytesRef("d"),
            NewBytesRef("e"),
            NewBytesRef("a"),
            NewBytesRef("e")
        };
        w.AddBatch(SimpleBatch(4, new ArrayBinaryColumn("set", SortedSetDocValuesField.TYPE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedSetDocValues dv = leaf.GetSortedSetDocValues("set");
        string[][] expectedPerDoc = new[]
        {
            new[]
            {
                "a",
                "b"
            },
            new[]
            {
                "c"
            },
            new[]
            {
                "b",
                "d",
                "e"
            },
            new[]
            {
                "a",
                "e"
            }
        };
        for (int d = 0; d < expectedPerDoc.Length; d++)
        {
            AssertEquals(d, dv.NextDoc());
            AssertEquals(expectedPerDoc[d].Length, dv.DocValueCount());
            for (int i = 0; i < expectedPerDoc[d].Length; i++)
            {
                long ord = dv.NextOrd();
                AssertEquals(NewBytesRef(expectedPerDoc[d][i]), dv.LookupOrd(ord));
            }
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseBinaryPoints()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // 1-D, 4-byte binary points (sort-encoded ints).
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(int));
        type.Freeze();
        int[] rawValues = new[]
        {
            -100,
            0,
            1,
            42,
            999
        };
        BytesRef[] encoded = new BytesRef[rawValues.Length];
        for (int i = 0; i < rawValues.Length; i++)
        {
            byte[] b = new byte[sizeof(int)];
            NumericUtils.IntToSortableBytes(rawValues[i], b, 0);
            encoded[i] = new BytesRef(b);
        }

        w.AddBatch(SimpleBatch(rawValues.Length, new ArrayDenseBinaryColumn("p", type, encoded)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        // All docs match a full-range query.
        byte[] minB = new byte[sizeof(int)];
        byte[] maxB = new byte[sizeof(int)];
        NumericUtils.IntToSortableBytes(int.MinValue, minB, 0);
        NumericUtils.IntToSortableBytes(int.MaxValue, maxB, 0);
        AssertEquals(rawValues.Length, searcher.Count(BinaryPoint.NewRangeQuery("p", minB, maxB)));
        // Exact queries for first, last, and a middle value.
        foreach (int raw in new int[]
        {
            rawValues[0],
            rawValues[rawValues.Length - 1],
            rawValues[2]
        }

        )
        {
            byte[] exact = new byte[sizeof(int)];
            NumericUtils.IntToSortableBytes(raw, exact, 0);
            AssertEquals(1, searcher.Count(BinaryPoint.NewExactQuery("p", exact)));
        }

        // A value that was not indexed should match nothing.
        byte[] absent = new byte[sizeof(int)];
        NumericUtils.IntToSortableBytes(-1, absent, 0);
        AssertEquals(0, searcher.Count(BinaryPoint.NewExactQuery("p", absent)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseBinaryPointsWithSortedDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // SORTED DV + 1-D 4-byte points. Same BytesRef serves both.
        FieldType type = new FieldType();
        type.SetDocValuesType(DocValuesType.SORTED);
        type.SetDimensions(1, sizeof(int));
        type.Freeze();
        // 4 docs; sort-encoded ints are used for both DV and points.
        int n = 4;
        BytesRef[] encoded = new BytesRef[n];
        for (int i = 0; i < n; i++)
        {
            byte[] b = new byte[sizeof(int)];
            NumericUtils.IntToSortableBytes(i * 10, b, 0);
            encoded[i] = new BytesRef(b);
        }

        w.AddBatch(SimpleBatch(n, new ArrayDenseBinaryColumn("sdv", type, encoded)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        IndexSearcher searcher = new IndexSearcher(leaf);
        // Verify sorted DV: all 4 docs should have DV (4 distinct values).
        SortedDocValues dv = leaf.GetSortedDocValues("sdv");
        AssertNotNull(dv);
        AssertEquals(n, dv.GetValueCount());
        for (int i = 0; i < n; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(encoded[i], dv.LookupOrd(dv.OrdValue()));
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        // Verify points: exact query for each encoded value returns exactly 1 doc.
        for (int i = 0; i < n; i++)
        {
            AssertEquals(1, searcher.Count(BinaryPoint.NewExactQuery("sdv", (byte[])encoded[i].bytes.Clone())));
        }

        // Range query spanning all values.
        byte[] minB = new byte[sizeof(int)];
        byte[] maxB = new byte[sizeof(int)];
        NumericUtils.IntToSortableBytes(int.MinValue, minB, 0);
        NumericUtils.IntToSortableBytes(int.MaxValue, maxB, 0);
        AssertEquals(n, searcher.Count(BinaryPoint.NewRangeQuery("sdv", minB, maxB)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseBinaryPointsLargeBatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // 1-D, 8-bytes-per-dim binary points: packedLen = 8, chunk = 4096/8 = 512.
        int bytesPerDim = sizeof(long) ;
        FieldType type = new FieldType();
        type.SetDimensions(1, bytesPerDim);
        type.Freeze();
        // n = 1100 > 2 * 512 → loop runs at least 3 times.
        int n = 1100;
        BytesRef[] encoded = new BytesRef[n];
        for (int i = 0; i < n; i++)
        {
            byte[] b = new byte[bytesPerDim];
            NumericUtils.LongToSortableBytes(i * 1000000L - 100L, b, 0);
            encoded[i] = new BytesRef(b);
        }

        w.AddBatch(SimpleBatch(n, new ArrayDenseBinaryColumn("p1d8", type, encoded)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        // All docs indexed.
        byte[] minB = new byte[bytesPerDim];
        byte[] maxB = new byte[bytesPerDim];
        NumericUtils.LongToSortableBytes(long.MinValue, minB, 0);
        NumericUtils.LongToSortableBytes(long.MaxValue, maxB, 0);
        AssertEquals(n, searcher.Count(BinaryPoint.NewRangeQuery("p1d8", minB, maxB)));
        // Values at and around the chunk boundary (index 511 / 512) round-trip correctly.
        AssertEquals(1, searcher.Count(BinaryPoint.NewExactQuery("p1d8", (byte[])encoded[511].bytes.Clone())));
        AssertEquals(1, searcher.Count(BinaryPoint.NewExactQuery("p1d8", (byte[])encoded[512].bytes.Clone())));
        // A value that was not indexed.
        byte[] absent = new byte[bytesPerDim];
        // sorts above everything we indexed
        absent[0] = (byte)(0xFF);
        AssertEquals(0, searcher.Count(BinaryPoint.NewExactQuery("p1d8", absent)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseBinaryPointsContiguousFill()
    {
        // packedLen = 8, perChunk = 512
        int bytesPerDim = sizeof(long) ;
        // spans two chunk iterations (512 + 88)
        int n = 600;
        FieldType type = new FieldType();
        type.SetDimensions(1, bytesPerDim);
        type.Freeze();
        // Build both representations from the same encoded values.
        BytesRef[] perValueArray = new BytesRef[n];
        byte[] packedFlat = new byte[n * bytesPerDim];
        for (int i = 0; i < n; i++)
        {
            byte[] b = new byte[bytesPerDim];
            NumericUtils.LongToSortableBytes(i * 500L, b, 0);
            perValueArray[i] = new BytesRef(b);
            Array.Copy(b, 0, packedFlat, i * bytesPerDim, bytesPerDim);
        }

        // Index via the default per-value path (ArrayDenseBinaryColumn).
        Lucene.Store.Directory dirDefault = NewDirectory();
        Lucene.Index.IndexWriter wDefault = new Lucene.Index.IndexWriter(dirDefault, NewIndexWriterConfig());
        wDefault.AddBatch(SimpleBatch(n, new ArrayDenseBinaryColumn("p", type, perValueArray)));
        Lucene.Index.DirectoryReader rDefault = DirectoryReader.Open(wDefault);
        IndexSearcher searcherDefault = new IndexSearcher(rDefault);
        // Index via the contiguous bulk-copy override path (ContiguousDenseBinaryColumn).
        Lucene.Store.Directory dirBulk = NewDirectory();
        Lucene.Index.IndexWriter wBulk = new Lucene.Index.IndexWriter(dirBulk, NewIndexWriterConfig());
        wBulk.AddBatch(SimpleBatch(n, new ContiguousDenseBinaryColumn("p", type, packedFlat, bytesPerDim)));
        Lucene.Index.DirectoryReader rBulk = DirectoryReader.Open(wBulk);
        IndexSearcher searcherBulk = new IndexSearcher(rBulk);
        // Both indexes must return the same results for a full range query.
        byte[] minB = new byte[bytesPerDim];
        byte[] maxB = new byte[bytesPerDim];
        NumericUtils.LongToSortableBytes(long.MinValue, minB, 0);
        NumericUtils.LongToSortableBytes(long.MaxValue, maxB, 0);
        AssertEquals(n, searcherDefault.Count(BinaryPoint.NewRangeQuery("p", minB, maxB)));
        AssertEquals(n, searcherBulk.Count(BinaryPoint.NewRangeQuery("p", minB, maxB)));
        // Exact queries for a sample of values, including the chunk boundary (index 511/512).
        foreach (int idx in new int[]
        {
            0,
            1,
            255,
            511,
            512,
            513,
            n - 1
        }

        )
        {
            byte[] exact = (byte[])perValueArray[idx].bytes.Clone();
            AssertEquals("default path mismatch at idx=" + idx, 1, searcherDefault.Count(BinaryPoint.NewExactQuery("p", exact)));
            AssertEquals("bulk override path mismatch at idx=" + idx, 1, searcherBulk.Count(BinaryPoint.NewExactQuery("p", exact)));
        }

        rDefault.Dispose();
        wDefault.Dispose();
        dirDefault.Dispose();
        rBulk.Dispose();
        wBulk.Dispose();
        dirBulk.Dispose();
    }
}