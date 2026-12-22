using static Lucene.Document.Column.ColumnBatchTestUtil;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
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
public class TestColumnBatchLongColumn : LuceneTestCase
{
    public virtual void TestNumericDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        long[] values = new long[]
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
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("numeric", NumericDocValuesField.TYPE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues dv = leaf.GetNumericDocValues("numeric");
        for (int i = 0; i < values.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LongValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedNumericDocValues()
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
        long[] values = new long[]
        {
            5,
            15,
            25
        };
        w.AddBatch(SimpleBatch(2, new ArrayLongColumn("sortedNumeric", SortedNumericDocValuesField.TYPE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("sortedNumeric");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(2, dv.DocValueCount());
        AssertEquals(5, dv.NextValue());
        AssertEquals(15, dv.NextValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(25, dv.NextValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparseDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Only doc 1 has a value (docs 0 and 2 are missing)
        int[] docIds = new[]
        {
            1
        };
        long[] values = new long[]
        {
            42
        };
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("sparse", NumericDocValuesField.TYPE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues dv = leaf.GetNumericDocValues("sparse");
        AssertEquals(1, dv.NextDoc());
        AssertEquals(42, dv.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointsColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Create a points-only FieldType (1 dimension, sizeof(int))
        FieldType pointType = new FieldType();
        pointType.SetDimensions(1, sizeof(int));
        pointType.Freeze();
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

        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("point", pointType, LongColumn.NumericKindEnum.INT, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(IntPoint.NewExactQuery("point", 10)));
        AssertEquals(1, searcher.Count(IntPoint.NewExactQuery("point", 20)));
        AssertEquals(1, searcher.Count(IntPoint.NewExactQuery("point", 30)));
        AssertEquals(0, searcher.Count(IntPoint.NewExactQuery("point", 99)));
        AssertEquals(3, searcher.Count(IntPoint.NewRangeQuery("point", 10, 30)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointsWithDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // 1D int points + SORTED_NUMERIC DV via the compat layer.
        FieldType pointAndDvType = new FieldType();
        pointAndDvType.SetDimensions(1, sizeof(int));
        pointAndDvType.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        pointAndDvType.Freeze();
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

        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("field", pointAndDvType, LongColumn.NumericKindEnum.INT, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(IntPoint.NewExactQuery("field", 10)));
        AssertEquals(3, searcher.Count(IntPoint.NewRangeQuery("field", 10, 30)));
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("field");
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(raw[i], dv.NextValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestSparsePointsColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType pointType = new FieldType();
        pointType.SetDimensions(1, sizeof(int));
        pointType.Freeze();
        // Only doc 1 out of 3 has a point value
        int[] docIds = new[]
        {
            1
        };
        long[] values = new long[]
        {
            42
        };
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("point", pointType, LongColumn.NumericKindEnum.INT, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(IntPoint.NewExactQuery("point", 42)));
        AssertEquals(0, searcher.Count(IntPoint.NewExactQuery("point", 0)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredLongColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // stored + NUMERIC doc values
        FieldType storedNumericType = new FieldType();
        storedNumericType.SetStored(true);
        storedNumericType.SetDocValuesType(DocValuesType.NUMERIC);
        storedNumericType.Freeze();
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        long[] values = new long[]
        {
            100,
            200,
            300
        };
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("val", storedNumericType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        // Verify stored fields
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < 3; i++)
        {
            Lucene.Document.Document doc = storedFields.Document(i);
            AssertEquals(values[i], doc.GetField("val").NumericValue().LongValue());
        }

        // Verify doc values
        NumericDocValues dv = leaf.GetNumericDocValues("val");
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredOnlyColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // stored only — no doc values, no points
        FieldType storedOnlyType = new FieldType();
        storedOnlyType.SetStored(true);
        storedOnlyType.Freeze();
        int[] docIds = new[]
        {
            0,
            1,
            2
        };
        long[] values = new long[]
        {
            10,
            20,
            30
        };
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("stored", storedOnlyType, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < 3; i++)
        {
            Lucene.Document.Document doc = storedFields.Document(i);
            AssertEquals(values[i], doc.GetField("stored").NumericValue().LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredPointsColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // stored + points
        FieldType storedPointType = new FieldType();
        storedPointType.SetStored(true);
        storedPointType.SetDimensions(1, sizeof(int));
        storedPointType.Freeze();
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

        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("pt", storedPointType, LongColumn.NumericKindEnum.INT, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        // Verify stored fields — decoded as ints.
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < raw.Length; i++)
        {
            Lucene.Document.Document doc = storedFields.Document(i);
            AssertEquals(raw[i], doc.GetField("pt").NumericValue().IntValue());
        }

        // Verify points
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(1, searcher.Count(IntPoint.NewExactQuery("pt", 10)));
        AssertEquals(3, searcher.Count(IntPoint.NewRangeQuery("pt", 10, 30)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseNumericDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        long[] values = new long[]
        {
            100,
            200,
            300
        };
        w.AddBatch(SimpleBatch(3, new ArrayDenseLongColumn("val", NumericDocValuesField.TYPE, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues dv = leaf.GetNumericDocValues("val");
        for (int i = 0; i < 3; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseSortedNumericDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        long[] values = new long[]
        {
            10,
            20,
            30,
            40,
            50
        };
        w.AddBatch(SimpleBatch(5, new ArrayDenseLongColumn("val", SortedNumericDocValuesField.TYPE, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("val");
        for (int i = 0; i < 5; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(1, dv.DocValueCount());
            AssertEquals(values[i], dv.NextValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestIntSparseNumericDocValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // Sparse: only docs 0 and 2 have values.
        int[] docIds = new[]
        {
            0,
            2
        };
        int[] raw = new[]
        {
            -7,
            9
        };
        long[] values = new long[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = raw[i];
        }

        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("val", NumericDocValuesField.TYPE, LongColumn.NumericKindEnum.INT, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues dv = leaf.GetNumericDocValues("val");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(-7, dv.LongValue());
        AssertEquals(2, dv.NextDoc());
        AssertEquals(9, dv.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestLongColumnPointWidthMismatchThrows()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType pointType = new FieldType();
        // expects 4 bytes
        pointType.SetDimensions(1, sizeof(int));
        pointType.Freeze();
        // LONG kind implies 8-byte point bytes; should fail validation against a 4-byte point type.
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayLongColumn("pt", pointType, LongColumn.NumericKindEnum.LONG, new int[] { 0 }, new long[] { 1 })))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestLongColumnMultiDimPointsThrows()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType pointType = new FieldType();
        pointType.SetDimensions(2, sizeof(long) );
        pointType.Freeze();
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayLongColumn("pt", pointType, new int[] { 0 }, new long[] { 1 })))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDenseLongColumnWithStoredFields()
    {
        // Covers the "single column consumed by both passes via fresh cursors" case: a dense
        // LongColumn with stored+numeric DV. Row pass uses tuples(), column pass uses values().
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType storedNumericType = new FieldType();
        storedNumericType.SetStored(true);
        storedNumericType.SetDocValuesType(DocValuesType.NUMERIC);
        storedNumericType.Freeze();
        long[] values = new long[]
        {
            100,
            200,
            300,
            400
        };
        w.AddBatch(SimpleBatch(4, new ArrayDenseLongColumn("val", storedNumericType, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < values.Length; i++)
        {
            AssertEquals(values[i], storedFields.Document(i).GetField("val").NumericValue().LongValue());
        }

        NumericDocValues dv = leaf.GetNumericDocValues("val");
        for (int i = 0; i < values.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredTypeIntegerFromLongColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetStored(true);
        type.Freeze();
        int[] raw = new[]
        {
            1,
            -2,
            3
        };
        long[] values = new long[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = raw[i];
        }

        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.INT, new int[] { 0, 1, 2 }, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(raw[i], storedFields.Document(i).GetField("val").NumericValue().IntValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredTypeLongFromLongColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetStored(true);
        type.Freeze();
        long[] raw = new[]
        {
            long.MinValue,
            0L,
            long.MaxValue
        };
        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("val", type, new int[] { 0, 1, 2 }, (long[])raw.Clone())));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(raw[i], storedFields.Document(i).GetField("val").NumericValue().LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredTypeFloatFromLongColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetStored(true);
        type.Freeze();
        float[] raw = new[]
        {
            1.5F,
            -2.25F,
            float.MaxValue
        };
        long[] values = new long[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = NumericUtils.FloatToSortableInt(raw[i]);
        }

        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.FLOAT, new int[] { 0, 1, 2 }, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(raw[i], storedFields.Document(i).GetField("val").NumericValue().FloatValue(), 0F);
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredTypeDoubleFromLongColumn()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetStored(true);
        type.Freeze();
        double[] raw = new[]
        {
            1.5D,
            -2.25D,
            double.MaxValue
        };
        long[] values = new long[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = NumericUtils.DoubleToSortableLong(raw[i]);
        }

        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.DOUBLE, new int[] { 0, 1, 2 }, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(raw[i], storedFields.Document(i).GetField("val").NumericValue().DoubleValue(), 0D);
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredTypeFloatWithNumericDV()
    {
        // FLOAT kind on a LongColumn that also feeds NumericDV.
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetStored(true);
        type.SetDocValuesType(DocValuesType.NUMERIC);
        type.Freeze();
        float[] raw = new[]
        {
            1.5F,
            -2.25F,
            42.0F
        };
        long[] values = new long[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = NumericUtils.FloatToSortableInt(raw[i]);
        }

        w.AddBatch(SimpleBatch(3, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.FLOAT, new int[] { 0, 1, 2 }, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        // Stored values decoded as floats.
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(raw[i], storedFields.Document(i).GetField("val").NumericValue().FloatValue(), 0F);
        }

        // NumericDV stores the sortable-int encoding sign-extended to long.
        NumericDocValues dv = leaf.GetNumericDocValues("val");
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredTypeIntegerWithNumericDV()
    {
        // INT kind on a LongColumn that also feeds NumericDV.
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetStored(true);
        type.SetDocValuesType(DocValuesType.NUMERIC);
        type.Freeze();
        int[] raw = new[]
        {
            int.MinValue,
            -1,
            0,
            42,
            int.MaxValue
        };
        long[] values = new long[raw.Length];
        int[] docIds = new int[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            docIds[i] = i;
            values[i] = raw[i];
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.INT, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(raw[i], storedFields.Document(i).GetField("val").NumericValue().IntValue());
        }

        NumericDocValues dv = leaf.GetNumericDocValues("val");
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(raw[i], dv.LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestStoredTypeDoubleWithNumericDV()
    {
        // DOUBLE kind on a LongColumn that also feeds NumericDV.
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetStored(true);
        type.SetDocValuesType(DocValuesType.NUMERIC);
        type.Freeze();
        double[] raw = new[]
        {
            double.NegativeInfinity,
            -1.5D,
            0.0D,
            2.25D,
            double.PositiveInfinity
        };
        long[] values = new long[raw.Length];
        int[] docIds = new int[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            docIds[i] = i;
            values[i] = NumericUtils.DoubleToSortableLong(raw[i]);
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.DOUBLE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        StoredFields storedFields = leaf.StoredFields();
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(raw[i], storedFields.Document(i).GetField("val").NumericValue().DoubleValue(), 0D);
        }

        NumericDocValues dv = leaf.GetNumericDocValues("val");
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericKindIntPointsAndDV()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(int));
        type.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        type.Freeze();
        int[] raw = new[]
        {
            -5,
            -1,
            0,
            7,
            int.MaxValue
        };
        long[] values = new long[raw.Length];
        int[] docIds = new int[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            docIds[i] = i;
            values[i] = raw[i];
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.INT, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("val");
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(1, dv.DocValueCount());
            AssertEquals(raw[i], dv.NextValue());
        }

        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(raw.Length, searcher.Count(IntPoint.NewRangeQuery("val", int.MinValue, int.MaxValue)));
        AssertEquals(1, searcher.Count(IntPoint.NewExactQuery("val", -5)));
        AssertEquals(3, searcher.Count(IntPoint.NewRangeQuery("val", -1, 7)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericKindLongPointsAndDV()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(long) );
        type.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        type.Freeze();
        long[] raw = new[]
        {
            long.MinValue,
            -100L,
            0L,
            42L,
            long.MaxValue
        };
        int[] docIds = new int[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            docIds[i] = i;
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayLongColumn("val", type, docIds, (long[])raw.Clone())));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("val");
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(raw[i], dv.NextValue());
        }

        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(raw.Length, searcher.Count(LongPoint.NewRangeQuery("val", long.MinValue, long.MaxValue)));
        AssertEquals(1, searcher.Count(LongPoint.NewExactQuery("val", long.MinValue)));
        AssertEquals(3, searcher.Count(LongPoint.NewRangeQuery("val", -100L, 42L)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericKindFloatPointsAndDV()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(float));
        type.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        type.Freeze();
        float[] raw = new[]
        {
            Float.NEGATIVE_INFINITY,
            -1.5F,
            0.0F,
            2.25F,
            Float.POSITIVE_INFINITY
        };
        long[] values = new long[raw.Length];
        int[] docIds = new int[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            docIds[i] = i;
            values[i] = NumericUtils.FloatToSortableInt(raw[i]);
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.FLOAT, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        // DV stores the sortable-int encoding; decode via sortableIntToFloat.
        SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("val");
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(raw[i], NumericUtils.SortableIntToFloat((int)(dv.NextValue())), 0F);
        }

        // Points sort numerically.
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(raw.Length, searcher.Count(FloatPoint.NewRangeQuery("val", Float.NEGATIVE_INFINITY, Float.POSITIVE_INFINITY)));
        AssertEquals(1, searcher.Count(FloatPoint.NewExactQuery("val", -1.5F)));
        AssertEquals(3, searcher.Count(FloatPoint.NewRangeQuery("val", -1.5F, 2.25F)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericKindDoublePointsAndDV()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(double));
        type.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        type.Freeze();
        double[] raw = new[]
        {
            double.NegativeInfinity,
            -1.5D,
            0.0D,
            2.25D,
            double.PositiveInfinity
        };
        long[] values = new long[raw.Length];
        int[] docIds = new int[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            docIds[i] = i;
            values[i] = NumericUtils.DoubleToSortableLong(raw[i]);
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.DOUBLE, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("val");
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(raw[i], NumericUtils.SortableLongToDouble(dv.NextValue()), 0D);
        }

        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(raw.Length, searcher.Count(DoublePoint.NewRangeQuery("val", double.NegativeInfinity, double.PositiveInfinity)));
        AssertEquals(1, searcher.Count(DoublePoint.NewExactQuery("val", -1.5D)));
        AssertEquals(3, searcher.Count(DoublePoint.NewRangeQuery("val", -1.5D, 2.25D)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericKindPointsAndDVMultiDimRejected()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // 2D int: scenario 3 requires 1D.
        FieldType type = new FieldType();
        type.SetDimensions(2, sizeof(int));
        type.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        type.Freeze();
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.LONG, new int[] { 0 }, new long[] { 1L })))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericKindPointsAndDVWidthMismatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        // FLOAT kind requires a 4-byte point field; declaring sizeof(long)  should throw.
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(long) );
        type.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        type.Freeze();
        ExpectThrows(typeof(ArgumentException), (() => w.AddBatch(SimpleBatch(1, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.FLOAT, new int[] { 0 }, new long[] { 1L })))));
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericKindFloatDVOnly()
    {
        // DV only (no points): LongColumn stores the long value unchanged. For FLOAT, callers feed
        // sortable-int bits in the low 32 bits, and DV reads them back sign-extended to long.
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDocValuesType(DocValuesType.NUMERIC);
        type.Freeze();
        float[] raw = new[]
        {
            1.5F,
            -2.25F,
            float.MaxValue
        };
        long[] values = new long[raw.Length];
        int[] docIds = new int[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            docIds[i] = i;
            values[i] = NumericUtils.FloatToSortableInt(raw[i]);
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayLongColumn("val", type, LongColumn.NumericKindEnum.FLOAT, docIds, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues dv = leaf.GetNumericDocValues("val");
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LongValue());
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDensePointsIntOnly()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(int));
        type.Freeze();
        int[] raw = new[]
        {
            int.MinValue,
            -7,
            0,
            13,
            int.MaxValue
        };
        long[] values = new long[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = raw[i];
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayDenseLongColumn("v", type, LongColumn.NumericKindEnum.INT, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(raw.Length, searcher.Count(IntPoint.NewRangeQuery("v", int.MinValue, int.MaxValue)));
        AssertEquals(1, searcher.Count(IntPoint.NewExactQuery("v", -7)));
        AssertEquals(1, searcher.Count(IntPoint.NewExactQuery("v", 13)));
        AssertEquals(0, searcher.Count(IntPoint.NewExactQuery("v", 99)));
        AssertEquals(3, searcher.Count(IntPoint.NewRangeQuery("v", -7, 13)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDensePointsLongOnly()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(long) );
        type.Freeze();
        long[] values = new[]
        {
            long.MinValue,
            -100L,
            0L,
            42L,
            long.MaxValue
        };
        w.AddBatch(SimpleBatch(values.Length, new ArrayDenseLongColumn("v", type, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(values.Length, searcher.Count(LongPoint.NewRangeQuery("v", long.MinValue, long.MaxValue)));
        AssertEquals(1, searcher.Count(LongPoint.NewExactQuery("v", -100L)));
        AssertEquals(3, searcher.Count(LongPoint.NewRangeQuery("v", -100L, 42L)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDensePointsFloatOnly()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(float));
        type.Freeze();
        float[] raw = new[]
        {
            Float.NEGATIVE_INFINITY,
            -1.5F,
            0.0F,
            2.25F,
            Float.POSITIVE_INFINITY
        };
        long[] values = new long[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = NumericUtils.FloatToSortableInt(raw[i]);
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayDenseLongColumn("v", type, LongColumn.NumericKindEnum.FLOAT, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(raw.Length, searcher.Count(FloatPoint.NewRangeQuery("v", Float.NEGATIVE_INFINITY, Float.POSITIVE_INFINITY)));
        AssertEquals(1, searcher.Count(FloatPoint.NewExactQuery("v", -1.5F)));
        AssertEquals(3, searcher.Count(FloatPoint.NewRangeQuery("v", -1.5F, 2.25F)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDensePointsDoubleOnly()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(double));
        type.Freeze();
        double[] raw = new[]
        {
            double.NegativeInfinity,
            -1.5,
            0.0,
            2.25,
            double.PositiveInfinity
        };
        long[] values = new long[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = NumericUtils.DoubleToSortableLong(raw[i]);
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayDenseLongColumn("v", type, LongColumn.NumericKindEnum.DOUBLE, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(raw.Length, searcher.Count(DoublePoint.NewRangeQuery("v", double.NegativeInfinity, double.PositiveInfinity)));
        AssertEquals(1, searcher.Count(DoublePoint.NewExactQuery("v", -1.5)));
        AssertEquals(3, searcher.Count(DoublePoint.NewRangeQuery("v", -1.5, 2.25)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDensePointsIntWithSortedNumericDV()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(int));
        type.SetDocValuesType(DocValuesType.SORTED_NUMERIC);
        type.Freeze();
        int[] raw = new[]
        {
            -5,
            -1,
            0,
            7,
            int.MaxValue
        };
        long[] values = new long[raw.Length];
        for (int i = 0; i < raw.Length; i++)
        {
            values[i] = raw[i];
        }

        w.AddBatch(SimpleBatch(raw.Length, new ArrayDenseLongColumn("v", type, LongColumn.NumericKindEnum.INT, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        SortedNumericDocValues dv = leaf.GetSortedNumericDocValues("v");
        for (int i = 0; i < raw.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(1, dv.DocValueCount());
            AssertEquals(raw[i], dv.NextValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(raw.Length, searcher.Count(IntPoint.NewRangeQuery("v", int.MinValue, int.MaxValue)));
        AssertEquals(3, searcher.Count(IntPoint.NewRangeQuery("v", -1, 7)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDensePointsLongWithNumericDV()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(long) );
        type.SetDocValuesType(DocValuesType.NUMERIC);
        type.Freeze();
        long[] values = new[]
        {
            long.MinValue,
            -100L,
            0L,
            42L,
            long.MaxValue
        };
        w.AddBatch(SimpleBatch(values.Length, new ArrayDenseLongColumn("v", type, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        LeafReader leaf = GetOnlyLeafReader(r);
        NumericDocValues dv = leaf.GetNumericDocValues("v");
        for (int i = 0; i < values.Length; i++)
        {
            AssertEquals(i, dv.NextDoc());
            AssertEquals(values[i], dv.LongValue());
        }

        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dv.NextDoc());
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(values.Length, searcher.Count(LongPoint.NewRangeQuery("v", long.MinValue, long.MaxValue)));
        AssertEquals(3, searcher.Count(LongPoint.NewRangeQuery("v", -100L, 42L)));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Dense long batch larger than {@code POINTS_BUFFER_LONG_VALUES} (512) so the chunked encoding
    /// loop in {@code PointValuesWriter#addDense1DLongValues} runs more than once.
    /// </summary>
    public virtual void TestDensePointsLongLargeBatch()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        FieldType type = new FieldType();
        type.SetDimensions(1, sizeof(long) );
        type.Freeze();
        // > 2 * 512 chunks
        int n = 1100;
        long[] values = new long[n];
        for (int i = 0; i < n; i++)
        {
            // mix of negative and positive
            values[i] = i * 1000000L - 100L;
        }

        w.AddBatch(SimpleBatch(n, new ArrayDenseLongColumn("v", type, values)));
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        IndexSearcher searcher = new IndexSearcher(r);
        AssertEquals(n, searcher.Count(LongPoint.NewRangeQuery("v", long.MinValue, long.MaxValue)));
        AssertEquals(1, searcher.Count(LongPoint.NewExactQuery("v", values[0])));
        AssertEquals(1, searcher.Count(LongPoint.NewExactQuery("v", values[n - 1])));
        // chunk boundary
        AssertEquals(1, searcher.Count(LongPoint.NewExactQuery("v", values[511])));
        AssertEquals(1, searcher.Count(LongPoint.NewExactQuery("v", values[512])));
        AssertEquals(0, searcher.Count(LongPoint.NewExactQuery("v", -1L)));
        AssertEquals(n, searcher.Count(LongPoint.NewRangeQuery("v", values[0], values[n - 1])));
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}