using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Util;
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

namespace Lucene.Search.Comparators;
public class TestNumericComparator : LuceneTestCase
{
    public virtual void TestEmptyCompetitiveIteratorOptimization()
    {
        int numDocs = AtLeast(1000);
        using (var dir = NewDirectory())
        {
            using (var writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    var doc = new Lucene.Document.Document();
                    doc.Add(NumericDocValuesField.IndexedField("long_field_1", i));
                    doc.Add(new LongPoint("long_field_2", i));
                    doc.Add(new NumericDocValuesField("long_field_2", i));
                    doc.Add(NumericDocValuesField.IndexedField("int_field_1", i));
                    doc.Add(new IntPoint("int_field_2", i));
                    doc.Add(new NumericDocValuesField("int_field_2", i));
                    doc.Add(NumericDocValuesField.IndexedField("float_field_1", i));
                    doc.Add(new FloatPoint("float_field_2", i));
                    doc.Add(new NumericDocValuesField("float_field_2", i));
                    doc.Add(NumericDocValuesField.IndexedField("double_field_1", i));
                    doc.Add(new DoublePoint("double_field_2", i));
                    doc.Add(new NumericDocValuesField("double_field_2", i));
                    writer.AddDocument(doc);
                }

                writer.ForceMerge(1);
                using (var reader = DirectoryReader.Open(writer))
                {
                    AssertEquals(1, reader.Leaves().Count);
                    var leafContext = reader.Leaves()[0];
                    // long field 1 ascending:
                    AssertLongField("long_field_1", false, -1, leafContext);
                    // long field 1 descending:
                    AssertLongField("long_field_1", true, numDocs + 1, leafContext);
                    // long field 2 ascending:
                    AssertLongField("long_field_2", false, -1, leafContext);
                    // long field 2 descending:
                    AssertLongField("long_field_2", true, numDocs + 1, leafContext);
                    // int field 1 ascending:
                    AssertIntField("int_field_1", false, -1, leafContext);
                    // int field 1 descending:
                    AssertIntField("int_field_1", true, numDocs + 1, leafContext);
                    // int field 2 ascending:
                    AssertIntField("int_field_2", false, -1, leafContext);
                    // int field 2 descending:
                    AssertIntField("int_field_2", true, numDocs + 1, leafContext);
                    // float field 1 ascending:
                    AssertFloatField("float_field_1", false, -1, leafContext);
                    // float field 1 descending:
                    AssertFloatField("float_field_1", true, numDocs + 1, leafContext);
                    // float field 2 ascending:
                    AssertFloatField("float_field_2", false, -1, leafContext);
                    // float field 2 descending:
                    AssertFloatField("float_field_2", true, numDocs + 1, leafContext);
                    // double field 1 ascending:
                    AssertDoubleField("double_field_1", false, -1, leafContext);
                    // double field 1 descending:
                    AssertDoubleField("double_field_1", true, numDocs + 1, leafContext);
                    // double field 2 ascending:
                    AssertDoubleField("double_field_2", false, -1, leafContext);
                    // double field 2 descending:
                    AssertDoubleField("double_field_2", true, numDocs + 1, leafContext);
                }
            }
        }
    }

    public virtual void TestEmptyCompetitiveIteratorOptimizationWithMissingValue()
    {
        int numDocs = AtLeast(1000);
        using (var dir = NewDirectory())
        {
            using (var writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                // index docs without missing values:
                for (int i = 0; i < numDocs; i++)
                {
                    var doc = new Lucene.Document.Document();
                    doc.Add(NumericDocValuesField.IndexedField("long_field_1", i));
                    doc.Add(new LongPoint("long_field_2", i));
                    doc.Add(new NumericDocValuesField("long_field_2", i));
                    writer.AddDocument(doc);
                    if (i % 100 == 0)
                    {
                        writer.Flush();
                    }
                }

                // Index one doc with without long_field_1 and long_field_2 fields
                var missingDoc = new Lucene.Document.Document();
                missingDoc.Add(new NumericDocValuesField("another_field", numDocs));
                writer.AddDocument(missingDoc);
                writer.Flush();
                using (var reader = DirectoryReader.Open(writer))
                {
                    var indexSearcher = NewSearcher(reader);
                    indexSearcher.SetQueryCache(null);
                    {
                        var sortField = new SortField("long_field_1", SortField.Type.LONG, false, long.MinValue);
                        var topDocs = indexSearcher.Search(MatchAllDocsQuery.INSTANCE, 3, new Sort(sortField));
                        AssertEquals(numDocs, topDocs.scoreDocs[0].doc);
                        AssertEquals(long.MinValue, ((FieldDoc)(topDocs.scoreDocs[0])).fields.GetValue(0));
                        AssertEquals(0, topDocs.scoreDocs[1].doc);
                        AssertEquals(0L, ((FieldDoc)(topDocs.scoreDocs[1])).fields.GetValue(0));
                        AssertEquals(1, topDocs.scoreDocs[2].doc);
                        AssertEquals(1L, ((FieldDoc)(topDocs.scoreDocs[2])).fields.GetValue(0));
                    }

                    {
                        var sortField = new SortField("long_field_2", SortField.Type.LONG, false, long.MinValue);
                        var topDocs = indexSearcher.Search(MatchAllDocsQuery.INSTANCE, 3, new Sort(sortField));
                        AssertEquals(numDocs, topDocs.scoreDocs[0].doc);
                        AssertEquals(long.MinValue, ((FieldDoc)(topDocs.scoreDocs[0])).fields.GetValue(0));
                        AssertEquals(0, topDocs.scoreDocs[1].doc);
                        AssertEquals(0L, ((FieldDoc)(topDocs.scoreDocs[1])).fields.GetValue(0));
                        AssertEquals(1, topDocs.scoreDocs[2].doc);
                        AssertEquals(1L, ((FieldDoc)(topDocs.scoreDocs[2])).fields.GetValue(0));
                    }
                }
            }
        }
    }

    public virtual void TestEmptyCompetitiveIteratorOptimizationAndHitsThresholdReached()
    {
        int numDocs = TestUtil.NextInt(Random(), 128, 512); // Below IndexSearcher.DEFAULT_HITS_THRESHOLD
        using (var dir = NewDirectory())
        {
            using (var writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    var doc = new Lucene.Document.Document();
                    doc.Add(NumericDocValuesField.IndexedField("field_1", i));
                    doc.Add(new LongPoint("field_2", i));
                    doc.Add(new NumericDocValuesField("field_2", i));
                    writer.AddDocument(doc);
                    if (i % 100 == 0)
                    {
                        writer.Flush();
                    }
                }

                using (var reader = DirectoryReader.Open(writer))
                {
                    var indexSearcher = NewSearcher(reader);
                    indexSearcher.SetQueryCache(null);
                    foreach (string field in new string[]
                    {
                        "field_1",
                        "field_2"
                    }

                    )
                    {
                        var sortField = new SortField(field, SortField.Type.LONG, false);
                        var topDocs = indexSearcher.Search(MatchAllDocsQuery.INSTANCE, 3, new Sort(sortField));
                        AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.relation);
                        AssertEquals(numDocs, topDocs.totalHits.value);
                        AssertEquals(0, topDocs.scoreDocs[0].doc);
                        AssertEquals(0L, ((FieldDoc)(topDocs.scoreDocs[0])).fields.GetValue(0));
                        AssertEquals(1, topDocs.scoreDocs[1].doc);
                        AssertEquals(1L, ((FieldDoc)(topDocs.scoreDocs[1])).fields.GetValue(0));
                        AssertEquals(2, topDocs.scoreDocs[2].doc);
                        AssertEquals(2L, ((FieldDoc)(topDocs.scoreDocs[2])).fields.GetValue(0));
                    }
                }
            }
        }
    }

    private static void AssertLongField(string fieldName, bool reverse, int bottom, LeafReaderContext leafContext)
    {
        var comparator1 = (LongComparator)(new SortField(fieldName, SortField.Type.LONG, reverse).GetComparator(1, Pruning.GREATER_THAN_OR_EQUAL_TO));
        comparator1.queueFull = true;
        comparator1.hitsThresholdReached = true;
        comparator1.bottom = bottom;
        var leafComparator = comparator1.GetLeafComparator(leafContext);
        leafComparator.SetScorer(null);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, leafComparator.CompetitiveIterator().NextDoc());
    }

    private static void AssertIntField(string fieldName, bool reverse, int bottom, LeafReaderContext leafContext)
    {
        var comparator1 = (IntComparator)(new SortField(fieldName, SortField.Type.INT, reverse).GetComparator(1, Pruning.GREATER_THAN_OR_EQUAL_TO));
        comparator1.queueFull = true;
        comparator1.hitsThresholdReached = true;
        comparator1.bottom = bottom;
        var leafComparator = comparator1.GetLeafComparator(leafContext);
        leafComparator.SetScorer(null);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, leafComparator.CompetitiveIterator().NextDoc());
    }

    private static void AssertFloatField(string fieldName, bool reverse, int bottom, LeafReaderContext leafContext)
    {
        var comparator1 = (FloatComparator)(new SortField(fieldName, SortField.Type.FLOAT, reverse).GetComparator(1, Pruning.GREATER_THAN_OR_EQUAL_TO));
        comparator1.queueFull = true;
        comparator1.hitsThresholdReached = true;
        comparator1.bottom = bottom;
        var leafComparator = comparator1.GetLeafComparator(leafContext);
        leafComparator.SetScorer(null);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, leafComparator.CompetitiveIterator().NextDoc());
    }

    private static void AssertDoubleField(string fieldName, bool reverse, int bottom, LeafReaderContext leafContext)
    {
        var comparator1 = (DoubleComparator)(new SortField(fieldName, SortField.Type.DOUBLE, reverse).GetComparator(1, Pruning.GREATER_THAN_OR_EQUAL_TO));
        comparator1.queueFull = true;
        comparator1.hitsThresholdReached = true;
        comparator1.bottom = bottom;
        var leafComparator = comparator1.GetLeafComparator(leafContext);
        leafComparator.SetScorer(null);
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, leafComparator.CompetitiveIterator().NextDoc());
    }
}