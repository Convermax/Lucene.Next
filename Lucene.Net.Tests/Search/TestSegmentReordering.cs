using Lucene.Document;
using Lucene.Index;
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

namespace Lucene.Search;
public class TestSegmentReordering : LuceneTestCase
{
    public virtual void TestSingleValuedNumericSorts()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 500; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new LongField("long_points", i, Field.Store.NO));
            doc.Add(NumericDocValuesField.IndexedField("long_skipper", i));
            doc.Add(new DoubleField("double_points", i * 1.5, Field.Store.NO));
            doc.Add(NumericDocValuesField.IndexedField("double_skipper", NumericUtils.DoubleToSortableLong(i * 1.5)));
            doc.Add(new IntField("int_points", i, Field.Store.NO));
            doc.Add(NumericDocValuesField.IndexedField("int_skipper", i));
            doc.Add(new FloatField("float_points", i * 1.5F, Field.Store.NO));
            doc.Add(NumericDocValuesField.IndexedField("float_skipper", NumericUtils.FloatToSortableInt(i * 1.5F)));
            writer.AddDocument(doc);
            if (i % 125 == 0)
            {
                writer.Commit();
            }
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertSegmentOrder(reader, Sort("long_points", SortField.Type.LONG, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("long_skipper", SortField.Type.LONG, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("int_points", SortField.Type.INT, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("int_skipper", SortField.Type.INT, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("double_points", SortField.Type.DOUBLE, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("double_skipper", SortField.Type.DOUBLE, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("float_points", SortField.Type.FLOAT, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("float_skipper", SortField.Type.FLOAT, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("long_points", SortField.Type.LONG, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("long_skipper", SortField.Type.LONG, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("int_points", SortField.Type.INT, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("int_skipper", SortField.Type.INT, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("double_points", SortField.Type.DOUBLE, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("double_skipper", SortField.Type.DOUBLE, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("float_points", SortField.Type.FLOAT, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("float_skipper", SortField.Type.FLOAT, false), 0, 1, 2, 3, 4);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiValuedSegmentSorts()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 1000; i += 2)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new LongField("long_points", i, Field.Store.NO));
            doc.Add(SortedNumericDocValuesField.IndexedField("long_skipper", i));
            doc.Add(new LongField("long_points", i + 1, Field.Store.NO));
            doc.Add(SortedNumericDocValuesField.IndexedField("long_skipper", i + 1));
            doc.Add(new DoubleField("double_points", i * 1.5, Field.Store.NO));
            doc.Add(SortedNumericDocValuesField.IndexedField("double_skipper", NumericUtils.DoubleToSortableLong(i * 1.5)));
            doc.Add(new DoubleField("double_points", i * 1.5 + 1, Field.Store.NO));
            doc.Add(SortedNumericDocValuesField.IndexedField("double_skipper", NumericUtils.DoubleToSortableLong(i * 1.5 + 1)));
            doc.Add(new IntField("int_points", i, Field.Store.NO));
            doc.Add(SortedNumericDocValuesField.IndexedField("int_skipper", i));
            doc.Add(new IntField("int_points", i + 1, Field.Store.NO));
            doc.Add(SortedNumericDocValuesField.IndexedField("int_skipper", i + 1));
            doc.Add(new FloatField("float_points", i * 1.5F, Field.Store.NO));
            doc.Add(SortedNumericDocValuesField.IndexedField("float_skipper", NumericUtils.FloatToSortableInt(i * 1.5F)));
            doc.Add(new FloatField("float_points", i * 1.5F + 1, Field.Store.NO));
            doc.Add(SortedNumericDocValuesField.IndexedField("float_skipper", NumericUtils.FloatToSortableInt(i * 1.5F + 1)));
            writer.AddDocument(doc);
            if (i % 250 == 0)
            {
                writer.Commit();
            }
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertSegmentOrder(reader, Msort("long_points", SortField.Type.LONG, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Msort("long_skipper", SortField.Type.LONG, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Msort("int_points", SortField.Type.INT, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Msort("int_skipper", SortField.Type.INT, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Msort("double_points", SortField.Type.DOUBLE, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Msort("double_skipper", SortField.Type.DOUBLE, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Msort("float_points", SortField.Type.FLOAT, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Msort("float_skipper", SortField.Type.FLOAT, true), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Msort("long_points", SortField.Type.LONG, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Msort("long_skipper", SortField.Type.LONG, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Msort("int_points", SortField.Type.INT, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Msort("int_skipper", SortField.Type.INT, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Msort("double_points", SortField.Type.DOUBLE, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Msort("double_skipper", SortField.Type.DOUBLE, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Msort("float_points", SortField.Type.FLOAT, false), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Msort("float_skipper", SortField.Type.FLOAT, false), 0, 1, 2, 3, 4);
        reader.Dispose();
        dir.Dispose();
    }

    private static Sort Msort(string field, SortField.Type type, bool reverse)
    {
        return new Sort(new SortedNumericSortField(field, type, reverse));
    }

    private static Sort Sort(string field, SortField.Type type, bool reverse)
    {
        return Sort(field, type, reverse, null);
    }

    private static Sort Sort(string field, SortField.Type type, bool reverse, object missingValue)
    {
        SortField sf = new SortField(field, type, reverse, missingValue);
        return new Sort(sf);
    }

    public virtual void TestNumericSegmentSortsWithMissingValues()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        for (int i = 0; i < 500; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("string", "foo", Field.Store.NO));
            if (i != 200)
            {
                doc.Add(new LongField("long_points", i, Field.Store.NO));
                doc.Add(NumericDocValuesField.IndexedField("long_skipper", i));
                doc.Add(new DoubleField("double_points", i * 1.5, Field.Store.NO));
                doc.Add(NumericDocValuesField.IndexedField("double_skipper", NumericUtils.DoubleToSortableLong(i * 1.5)));
                doc.Add(new IntField("int_points", i, Field.Store.NO));
                doc.Add(NumericDocValuesField.IndexedField("int_skipper", i));
                doc.Add(new FloatField("float_points", i * 1.5F, Field.Store.NO));
                doc.Add(NumericDocValuesField.IndexedField("float_skipper", NumericUtils.FloatToSortableInt(i * 1.5F)));
            }

            writer.AddDocument(doc);
            if (i % 125 == 0)
            {
                writer.Commit();
            }
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertSegmentOrder(reader, Sort("long_points", SortField.Type.LONG, true, long.MaxValue), 2, 4, 3, 1, 0);
        AssertSegmentOrder(reader, Sort("long_points", SortField.Type.LONG, false, long.MaxValue), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("long_points", SortField.Type.LONG, true, long.MinValue), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("long_points", SortField.Type.LONG, false, long.MinValue), 2, 0, 1, 3, 4);
        AssertSegmentOrder(reader, Sort("long_skipper", SortField.Type.LONG, true, long.MaxValue), 2, 4, 3, 1, 0);
        AssertSegmentOrder(reader, Sort("long_skipper", SortField.Type.LONG, false, long.MaxValue), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("long_skipper", SortField.Type.LONG, true, long.MinValue), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("long_skipper", SortField.Type.LONG, false, long.MinValue), 2, 0, 1, 3, 4);
        AssertSegmentOrder(reader, Sort("int_points", SortField.Type.INT, true, int.MaxValue), 2, 4, 3, 1, 0);
        AssertSegmentOrder(reader, Sort("int_points", SortField.Type.INT, false, int.MaxValue), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("int_points", SortField.Type.INT, true, int.MinValue), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("int_points", SortField.Type.INT, false, int.MinValue), 2, 0, 1, 3, 4);
        AssertSegmentOrder(reader, Sort("int_skipper", SortField.Type.INT, true, int.MaxValue), 2, 4, 3, 1, 0);
        AssertSegmentOrder(reader, Sort("int_skipper", SortField.Type.INT, false, int.MaxValue), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("int_skipper", SortField.Type.INT, true, int.MinValue), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("int_skipper", SortField.Type.INT, false, int.MinValue), 2, 0, 1, 3, 4);
        AssertSegmentOrder(reader, Sort("double_points", SortField.Type.DOUBLE, true, double.PositiveInfinity), 2, 4, 3, 1, 0);
        AssertSegmentOrder(reader, Sort("double_points", SortField.Type.DOUBLE, false, double.PositiveInfinity), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("double_points", SortField.Type.DOUBLE, true, double.NegativeInfinity), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("double_points", SortField.Type.DOUBLE, false, double.NegativeInfinity), 2, 0, 1, 3, 4);
        AssertSegmentOrder(reader, Sort("double_skipper", SortField.Type.DOUBLE, true, double.PositiveInfinity), 2, 4, 3, 1, 0);
        AssertSegmentOrder(reader, Sort("double_skipper", SortField.Type.DOUBLE, false, double.PositiveInfinity), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("double_skipper", SortField.Type.DOUBLE, true, double.NegativeInfinity), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("double_skipper", SortField.Type.DOUBLE, false, double.NegativeInfinity), 2, 0, 1, 3, 4);
        AssertSegmentOrder(reader, Sort("float_points", SortField.Type.FLOAT, true, Float.POSITIVE_INFINITY), 2, 4, 3, 1, 0);
        AssertSegmentOrder(reader, Sort("float_points", SortField.Type.FLOAT, false, Float.POSITIVE_INFINITY), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("float_points", SortField.Type.FLOAT, true, Float.NEGATIVE_INFINITY), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("float_points", SortField.Type.FLOAT, false, Float.NEGATIVE_INFINITY), 2, 0, 1, 3, 4);
        AssertSegmentOrder(reader, Sort("float_skipper", SortField.Type.FLOAT, true, Float.POSITIVE_INFINITY), 2, 4, 3, 1, 0);
        AssertSegmentOrder(reader, Sort("float_skipper", SortField.Type.FLOAT, false, Float.POSITIVE_INFINITY), 0, 1, 2, 3, 4);
        AssertSegmentOrder(reader, Sort("float_skipper", SortField.Type.FLOAT, true, Float.NEGATIVE_INFINITY), 4, 3, 2, 1, 0);
        AssertSegmentOrder(reader, Sort("float_skipper", SortField.Type.FLOAT, false, Float.NEGATIVE_INFINITY), 2, 0, 1, 3, 4);
        reader.Dispose();
        dir.Dispose();
    }

    private void AssertSegmentOrder(IndexReader reader, Sort sort, params int[] expectedOrds)
    {
        IList<LeafReaderContext> leaves = reader.Leaves();
        AssertEquals(expectedOrds.Length, leaves.Count);
        IndexReader reorderedReader = SegmentOrder.FromSort(sort).Reorder(reader);
        IList<LeafReaderContext> reorderedLeaves = reorderedReader.Leaves();
        for (int i = 0; i < expectedOrds.Length; i++)
        {
            AssertEquals(reorderedLeaves[i].Reader(), leaves[expectedOrds[i]].Reader());
        }
    }
}