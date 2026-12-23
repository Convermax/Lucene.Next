using static Lucene.Search.SortField;
using Lucene.Codecs;
using Lucene.Codecs.Lucene90;
using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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
public class TestSortOptimization : LuceneTestCase
{
    public virtual void TestLongSortOptimizationPointIndex()
    {
        TestLongSortOptimization(((field, value) => ListUtils.Of<IndexableField>(new LongPoint(field, value), new NumericDocValuesField(field, value))));
    }

    public virtual void TestLongSortOptimizationSkipperIndex()
    {
        TestLongSortOptimization(((field, value) => ListUtils.Of<IndexableField>(NumericDocValuesField.IndexedField(field, value))));
    }

    private void TestLongSortOptimization(Func<string, int, IList<IndexableField>> fieldsBuilder)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (IndexableField f in fieldsBuilder.Apply("my_field", i))
                doc.Add(f);
            writer.AddDocument(doc);
            // two segments
            if (i == 7000)
                writer.Flush();
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        SortField sortField = new SortField("my_field", SortField.Type.LONG);
        Sort sort = new Sort(sortField);
        int numHits = 3;
        {
            // simple sort
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(i, ((long)(fieldDoc.fields.GetValue(0))).IntValue());
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // paging sort with after
            long afterValue = 2;
            FieldDoc after = new FieldDoc(2, Float.NaN, new long[] { afterValue });
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, after);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(afterValue + 1 + i, fieldDoc.fields.GetValue(0));
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // test that if there is the secondary sort on _score, scores are filled correctly
            Sort sort2 = new Sort(sortField, FIELD_SCORE);
            TopDocs topDocs = AssertSearchHits(reader, sort2, numHits, null);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(i, ((long)(fieldDoc.fields.GetValue(0))).IntValue());
                float score = (float)(fieldDoc.fields.GetValue(1));
                AssertEquals(1.0, score, 0.001);
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // test that if numeric field is a secondary sort, no optimization is run
            Sort sort2 = new Sort(FIELD_SCORE, sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort2, numHits, null);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertEquals(topDocs.totalHits.value, numDocs); // assert that all documents were collected => optimization was not run
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// test that even if a field is not indexed with points, optimized sort still works as expected,
    /// although no optimization will be run
    /// </summary>
    public virtual void TestLongSortOptimizationOnFieldNotIndexedWithPoints()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(100);
        // my_field is not indexed with points
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("my_field", i));
            writer.AddDocument(doc);
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        SortField sortField = new SortField("my_field", SortField.Type.LONG);
        Sort sort = new Sort(sortField);
        int numHits = 3;
        TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
        AssertEquals(topDocs.scoreDocs.Length, numHits); // sort still works and returns expected number of docs
        for (int i = 0; i < numHits; i++)
        {
            FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
            // returns expected values
            AssertEquals(i, ((long)(fieldDoc.fields.GetValue(0))).IntValue());
        }

        AssertEquals(topDocs.totalHits.value, numDocs); // assert that all documents were collected => optimization was not run
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortOptimizationWithMissingValuesPointIndex()
    {
        TestSortOptimizationWithMissingValues(((field, value) => ListUtils.Of<IndexableField>(new LongPoint(field, value), new NumericDocValuesField(field, value))));
    }

    public virtual void TestSortOptimizationWithMissingValuesSkipperIndex()
    {
        TestSortOptimizationWithMissingValues(((field, value) => ListUtils.Of<IndexableField>(NumericDocValuesField.IndexedField(field, value))));
    }

    private void TestSortOptimizationWithMissingValues(Func<string, int, IList<IndexableField>> fieldsBuilder)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if ((i % 500) != 0)
            {
                // miss values on every 500th document
                foreach (IndexableField f in fieldsBuilder.Apply("my_field", i))
                    doc.Add(f);
            }

            writer.AddDocument(doc);
            // two segments
            if (i == 7000)
                writer.Flush();
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        int numHits = 3;
        {
            // test that optimization is run when missing value setting of SortField is competitive with
            // Pruning.GREATER_THAN_OR_EQUAL_TO
            SortField sortField = new SortField("my_field", SortField.Type.LONG, false, 0L);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // test that optimization is not run when missing value setting of SortField is competitive
            // with Pruning.SKIP
            SortField sortField1 = new SortField("my_field1", SortField.Type.LONG, false, 0L);
            SortField sortField2 = new SortField("my_field2", SortField.Type.LONG, false, 0L);
            Sort sort = new Sort(sortField1, sortField2);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertEquals(topDocs.totalHits.value, numDocs); // assert that all documents were collected => optimization was not run
        }

        {
            // test that optimization is run when missing value setting of SortField is NOT competitive
            SortField sortField = new SortField("my_field", SortField.Type.LONG, false, 100L);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // test that optimization is not run when missing value setting of SortField is competitive
            // with after on asc order
            long afterValue = long.MaxValue;
            int afterDocID = 10 + Random().NextInt(1000);
            FieldDoc after = new FieldDoc(afterDocID, Float.NaN, new long[] { afterValue });
            SortField sortField = new SortField("my_field", SortField.Type.LONG, false, long.MaxValue);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, after);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // test that optimization is not run when missing value setting of SortField is competitive
            // with after on desc order
            long afterValue = long.MaxValue;
            int afterDocID = 10 + Random().NextInt(1000);
            FieldDoc after = new FieldDoc(afterDocID, Float.NaN, new long[] { afterValue });
            SortField sortField = new SortField("my_field", SortField.Type.LONG, true, long.MaxValue);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, after);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // test that optimization is run when missing value setting of SortField is NOT competitive
            // with after on asc order
            long afterValue = 3L;
            FieldDoc after = new FieldDoc(3, Float.NaN, new long[] { afterValue });
            SortField sortField = new SortField("my_field", SortField.Type.LONG, false, 2L);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, after);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(afterValue + 1 + i, fieldDoc.fields.GetValue(0));
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericDocValuesOptimizationWithMissingValuesPointIndex()
    {
        TestNumericDocValuesOptimizationWithMissingValues(((field, value) => ListUtils.Of<IndexableField>(new LongPoint(field, value), new NumericDocValuesField(field, value))));
    }

    public virtual void TestNumericDocValuesOptimizationWithMissingValuesSkipperIndex()
    {
        TestNumericDocValuesOptimizationWithMissingValues(((field, value) => ListUtils.Of<IndexableField>(NumericDocValuesField.IndexedField(field, value))));
    }

    private void TestNumericDocValuesOptimizationWithMissingValues(Func<string, int, IList<IndexableField>> fieldsBuilder)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        int numDocs = AtLeast(10000);
        int missValuesNumDocs = numDocs / 2;
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (i <= missValuesNumDocs)
            {
            }
            else
            {
                foreach (IndexableField f in fieldsBuilder.Apply("my_field", i))
                    doc.Add(f);
            }

            writer.AddDocument(doc);
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        int numHits = 3;
        TopDocs topDocs1;
        TopDocs topDocs2;
        {
            // Test that optimization is run with NumericDocValues when missing value is NOT competitive
            SortField sortField = new SortField("my_field", SortField.Type.LONG, true, 0L);
            Sort sort = new Sort(sortField);
            topDocs1 = AssertSearchHits(reader, sort, numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs1.totalHits.value, numDocs);
        }

        {
            // Test that sort on sorted numeric field without sort optimization and with sort optimization
            // produce the same results
            SortField sortField = new SortField("my_field", SortField.Type.LONG, true, 0L);
            Sort sort = new Sort(sortField);
            sortField.SetOptimizeSortWithPoints(false);
            topDocs2 = AssertSearchHits(reader, sort, numHits, null);
            // assert that the resulting hits are the same
            AssertEquals(topDocs1.scoreDocs.Length, topDocs2.scoreDocs.Length);
            AssertEquals(topDocs1.scoreDocs.Length, numHits);
            ScoreDoc[] scoreDocs1 = topDocs1.scoreDocs;
            ScoreDoc[] scoreDocs2 = topDocs2.scoreDocs;
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(scoreDocs1[i]);
                FieldDoc fieldDoc2 = (FieldDoc)(scoreDocs2[i]);
                AssertEquals(fieldDoc.fields.GetValue(0), fieldDoc2.fields.GetValue(0));
                AssertEquals(fieldDoc.doc, fieldDoc2.doc);
            }

            AssertTrue(topDocs1.totalHits.value < topDocs2.totalHits.value);
        }

        {
            // Test that we can't do optimization via NumericDocValues when there are multiple comparators
            // missing values are not competitive
            SortField sortField1 = new SortField("my_field", SortField.Type.LONG, true, 0L);
            SortField sortField2 = new SortField("other", SortField.Type.LONG, true, 0L);
            Sort multiSorts = new Sort(new SortField[] { sortField1, sortField2 });
            TopDocs topDocs = AssertSearchHits(reader, multiSorts, numHits, null);
            // can't optimization with NumericDocValues when there are multiple comparators
            AssertEquals(topDocs.totalHits.value, numDocs);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortOptimizationEqualValuesPointIndex()
    {
        TestSortOptimizationEqualValues(((field, value) => ListUtils.Of<IndexableField>(new IntPoint(field, value), new NumericDocValuesField(field, value))));
    }

    public virtual void TestSortOptimizationEqualValuesSkipperIndex()
    {
        TestSortOptimizationEqualValues(((field, value) => ListUtils.Of<IndexableField>(NumericDocValuesField.IndexedField(field, value))));
    }

    private void TestSortOptimizationEqualValues(Func<string, int, IList<IndexableField>> fieldsBuilder)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        int numDocs = AtLeast(TEST_NIGHTLY ? 50000 : 10000);
        for (int i = 1; i <= numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (IndexableField f in fieldsBuilder.Apply("my_field1", 100))
                doc.Add(f);
            doc.Add(new NumericDocValuesField("my_field2", numDocs - i)); // diff values for the field my_field2
            writer.AddDocument(doc);
            // if there is only one segment, we could test that totalHits must always equal (numHits + 1)
            // two segments
            if (i == 7000 && Random().NextBoolean())
                writer.Flush();
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        int numHits = 3;
        {
            // test that sorting on a single field with equal values uses the optimization with
            // GREATER_THAN_OR_EQUAL_TO
            SortField sortField = new SortField("my_field1", SortField.Type.INT);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(100, fieldDoc.fields.GetValue(0));
            }

            if (reader.Leaves().Count == 1)
            {
                // if segment size equals one, totalHits should always equals numHits plus 1
                AssertEquals(topDocs.totalHits.value, numHits + 1);
            }

            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // test that sorting on a single field with equal values and after parameter
            // use the optimization with GREATER_THAN_OR_EQUAL_TO
            int afterValue = 100;
            int afterDocID = 10 + Random().NextInt(1000);
            SortField sortField = new SortField("my_field1", SortField.Type.INT);
            Sort sort = new Sort(sortField);
            FieldDoc after = new FieldDoc(afterDocID, Float.NaN, new int[] { afterValue });
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, after);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(100, fieldDoc.fields.GetValue(0));
                AssertTrue(fieldDoc.doc > afterDocID);
            }

            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // test that sorting on main field with equal values + another field for tie breaks doesn't
            // use optimization with Pruning.GREATER_THAN
            SortField sortField1 = new SortField("my_field1", SortField.Type.INT);
            SortField sortField2 = new SortField("my_field2", SortField.Type.INT);
            Sort sort = new Sort(sortField1, sortField2);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                // sort on 1st field as expected
                AssertEquals(100, fieldDoc.fields.GetValue(0));
                // sort on 2nd field as expected
                AssertEquals(i, fieldDoc.fields.GetValue(1));
            }

            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertEquals(topDocs.totalHits.value, numDocs); // assert that all documents were collected => optimization was not run
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestFloatSortOptimizationPointIndex()
    {
        TestFloatSortOptimization(((field, value) => ListUtils.Of<IndexableField>(new FloatPoint(field, value), new FloatDocValuesField(field, value))));
    }

    public virtual void TestFloatSortOptimizationSkpperIndex()
    {
        TestFloatSortOptimization(((field, value) => ListUtils.Of<IndexableField>(FloatDocValuesField.IndexedField(field, Float.FloatToRawIntBits(value)))));
    }

    private void TestFloatSortOptimization(Func<string, float, IList<IndexableField>> fieldsBuilder)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (IndexableField f in fieldsBuilder.Apply("my_field", 1F * i))
                doc.Add(f);
            writer.AddDocument(doc);
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        SortField sortField = new SortField("my_field", SortField.Type.FLOAT);
        Sort sort = new Sort(sortField);
        int numHits = 3;
        {
            // simple sort
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(1F * i, fieldDoc.fields.GetValue(0));
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test that a search with sort on [_doc, other fields] across multiple indices doesn't miss any
    /// documents.
    /// </summary>
    public virtual void TestDocSortOptimizationMultipleIndices()
    {
        int numIndices = 3;
        int numDocsInIndex = AtLeast(50);
        Lucene.Store.Directory[] dirs = new Lucene.Store.Directory[numIndices];
        Lucene.Index.DirectoryReader[] readers = new Lucene.Index.DirectoryReader[numIndices];
        for (int i = 0; i < numIndices; i++)
        {
            dirs[i] = NewDirectory();
            Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dirs[i], config))
            {
                for (int docID = 0; docID < numDocsInIndex; docID++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("my_field", docID * numIndices + i));
                    writer.AddDocument(doc);
                }

                writer.Flush();
            }

            readers[i] = DirectoryReader.Open(dirs[i]);
        }

        int size = 7;
        Sort sort = new Sort(FIELD_DOC, new SortField("my_field", SortField.Type.LONG));
        TopFieldDocs[] topDocs = new TopFieldDocs[numIndices];
        int curNumHits;
        FieldDoc after = null;
        long collectedDocs = 0;
        long totalDocs = 0;
        int numHits = 0;
        do
        {
            for (int i = 0; i < numIndices; i++)
            {
                topDocs[i] = AssertSearchHits(readers[i], sort, size, after);
                for (int docID = 0; docID < topDocs[i].scoreDocs.Length; docID++)
                {
                    topDocs[i].scoreDocs[docID].shardIndex = i;
                }

                collectedDocs += topDocs[i].totalHits.value;
                totalDocs += numDocsInIndex;
            }

            TopFieldDocs mergedTopDcs = TopDocs.Merge(sort, size, topDocs);
            curNumHits = mergedTopDcs.scoreDocs.Length;
            numHits += curNumHits;
            if (curNumHits > 0)
            {
                after = (FieldDoc)(mergedTopDcs.scoreDocs[curNumHits - 1]);
            }
        }
        while (curNumHits > 0);
        for (int i = 0; i < numIndices; i++)
        {
            readers[i].Dispose();
            dirs[i].Dispose();
        }

        int expectedNumHits = numDocsInIndex * numIndices;
        AssertEquals(expectedNumHits, numHits);
        AssertNonCompetitiveHitsAreSkipped(collectedDocs, totalDocs);
    }

    public virtual void TestDocSortOptimizationWithAfter()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(150);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            writer.AddDocument(doc);
            if ((i > 0) && (i % 50 == 0))
            {
                writer.Flush();
            }
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        int numHits = 10;
        int[] searchAfters = new[]
        {
            3,
            10,
            numDocs - 10
        };
        foreach (int searchAfter in searchAfters)
        {
            // sort by _doc with search after should trigger optimization
            {
                Sort sort = new Sort(FIELD_DOC);
                FieldDoc after = new FieldDoc(searchAfter, Float.NaN, new int[] { searchAfter });
                TopDocs topDocs = AssertSearchHits(reader, sort, numHits, after);
                int expNumHits = (searchAfter >= (numDocs - numHits)) ? (numDocs - searchAfter - 1) : numHits;
                AssertEquals(expNumHits, topDocs.scoreDocs.Length);
                for (int i = 0; i < topDocs.scoreDocs.Length; i++)
                {
                    int expectedDocID = searchAfter + 1 + i;
                    AssertEquals(expectedDocID, topDocs.scoreDocs[i].doc);
                }

                AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
                AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
            }

            // sort by _doc + _score with search after should trigger optimization
            {
                Sort sort = new Sort(FIELD_DOC, FIELD_SCORE);
                FieldDoc after = new FieldDoc(searchAfter, Float.NaN, new object[] { searchAfter, 1.0F });
                TopDocs topDocs = AssertSearchHits(reader, sort, numHits, after);
                int expNumHits = (searchAfter >= (numDocs - numHits)) ? (numDocs - searchAfter - 1) : numHits;
                AssertEquals(expNumHits, topDocs.scoreDocs.Length);
                for (int i = 0; i < topDocs.scoreDocs.Length; i++)
                {
                    int expectedDocID = searchAfter + 1 + i;
                    AssertEquals(expectedDocID, topDocs.scoreDocs[i].doc);
                }

                AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
                AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
            }

            // sort by _doc desc should not trigger optimization
            {
                Sort sort = new Sort(new SortField(null, SortField.Type.DOC, true));
                FieldDoc after = new FieldDoc(searchAfter, Float.NaN, new int[] { searchAfter });
                TopDocs topDocs = AssertSearchHits(reader, sort, numHits, after);
                int expNumHits = (searchAfter < numHits) ? searchAfter : numHits;
                AssertEquals(expNumHits, topDocs.scoreDocs.Length);
                for (int i = 0; i < topDocs.scoreDocs.Length; i++)
                {
                    int expectedDocID = searchAfter - 1 - i;
                    AssertEquals(expectedDocID, topDocs.scoreDocs[i].doc);
                }

                // assert that all documents were collected
                AssertEquals(numDocs, topDocs.totalHits.value);
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocSortOptimizationWithAfterCollectsAllDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(TEST_NIGHTLY ? 50000 : 5000);
        bool multipleSegments = Random().NextBoolean();
        int numDocsInSegment = numDocs / 10 + Random().NextInt(numDocs / 10);
        for (int i = 1; i <= numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            writer.AddDocument(doc);
            if (multipleSegments && (i % numDocsInSegment == 0))
            {
                writer.Flush();
            }
        }

        writer.Flush();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        int visitedHits = 0;
        FieldDoc after = null;
        while (visitedHits < numDocs)
        {
            int batch = 1 + Random().NextInt(500);
            TopFieldDocs topDocs = AssertSearchHits(reader, new Sort(FIELD_DOC), batch, after);
            int expectedHits = Math.Min(numDocs - visitedHits, batch);
            AssertEquals(expectedHits, topDocs.scoreDocs.Length);
            after = (FieldDoc)(topDocs.scoreDocs[expectedHits - 1]);
            for (int i = 0; i < topDocs.scoreDocs.Length; i++)
            {
                AssertEquals(visitedHits, topDocs.scoreDocs[i].doc);
                visitedHits++;
            }
        }

        AssertEquals(visitedHits, numDocs);
        IOUtils.Dispose(writer, reader, dir);
    }

    public virtual void TestDocSortOptimization()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(100);
        int seg = 1;
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new LongPoint("lf", i));
            doc.Add(new StoredField("slf", i));
            doc.Add(new StringField("tf", "seg" + seg, Field.Store.YES));
            writer.AddDocument(doc);
            if ((i > 0) && (i % 50 == 0))
            {
                writer.Flush();
                seg++;
            }
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        int numHits = 3;
        Sort sort = new Sort(FIELD_DOC);
        // sort by _doc should skip all non-competitive documents
        {
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            AssertEquals(numHits, topDocs.scoreDocs.Length);
            for (int i = 0; i < numHits; i++)
            {
                AssertEquals(i, topDocs.scoreDocs[i].doc);
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, 10);
        }

        // sort by _doc with a bool query should skip all non-competitive documents
        {
            int lowerRange = 40;
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(LongPoint.NewRangeQuery("lf", lowerRange, long.MaxValue), BooleanClause.Occur.MUST);
            bq.Add(new TermQuery(new Term("tf", "seg1")), BooleanClause.Occur.MUST);
            TopDocs topDocs = AssertSearchHits(reader, bq.Build(), sort, numHits, null);
            AssertEquals(numHits, topDocs.scoreDocs.Length);
            StoredFields storedFields = reader.StoredFields();
            for (int i = 0; i < numHits; i++)
            {
                Lucene.Document.Document d = storedFields.Document(topDocs.scoreDocs[i].doc);
                AssertEquals(Convert.ToString(i + lowerRange), d["slf"]);
                AssertEquals("seg1", d["tf"]);
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, 10);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test that sorting on _doc works correctly. This test goes through
    /// DefaultBulkSorter::scoreRange, where scorerIterator is BitSetIterator. As a conjunction of this
    /// BitSetIterator with DocComparator's iterator, we get BitSetConjunctionDISI.
    /// BitSetConjunctionDISI advances based on the DocComparator's iterator, and doesn't consider that
    /// its BitSetIterator may have advanced passed a certain doc.
    /// </summary>
    public virtual void TestDocSort()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = 4;
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "id" + i, Field.Store.NO));
            if (i < 2)
            {
                doc.Add(new LongPoint("lf", 1));
            }

            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean());
        searcher.SetQueryCache(null);
        int numHits = 10;
        int totalHitsThreshold = 10;
        Sort sort = new Sort(FIELD_DOC);
        {
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, totalHitsThreshold);
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(LongPoint.NewExactQuery("lf", 1), BooleanClause.Occur.MUST);
            bq.Add(new TermQuery(new Term("id", "id3")), BooleanClause.Occur.MUST_NOT);
            TopDocs topDocs = searcher.Search(bq.Build(), collectorManager);
            AssertEquals(2, topDocs.scoreDocs.Length);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointValidation()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new IntPoint("intField", 4));
        doc.Add(new NumericDocValuesField("intField", 4));
        doc.Add(new LongPoint("longField", 42));
        doc.Add(new NumericDocValuesField("longField", 42));
        doc.Add(new IntRange("intRange", new int[] { 1 }, new int[] { 10 }));
        doc.Add(new NumericDocValuesField("intRange", 4));
        writer.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean());
        SortField longSortOnIntField = new SortField("intField", SortField.Type.LONG);
        AssertThrows(typeof(ArgumentException), (() => searcher.Search(MatchAllDocsQuery.INSTANCE, 1, new Sort(longSortOnIntField))));
        // assert that when sort optimization is disabled we can use LONG sort on int field
        longSortOnIntField.SetOptimizeSortWithIndexedData(false);
        searcher.Search(MatchAllDocsQuery.INSTANCE, 1, new Sort(longSortOnIntField));
        SortField intSortOnLongField = new SortField("longField", SortField.Type.INT);
        AssertThrows(typeof(ArgumentException), (() => searcher.Search(MatchAllDocsQuery.INSTANCE, 1, new Sort(intSortOnLongField))));
        // assert that when sort optimization is disabled we can use INT sort on long field
        intSortOnLongField.SetOptimizeSortWithIndexedData(false);
        searcher.Search(MatchAllDocsQuery.INSTANCE, 1, new Sort(intSortOnLongField));
        SortField intSortOnIntRangeField = new SortField("intRange", SortField.Type.INT);
        AssertThrows(typeof(ArgumentException), (() => searcher.Search(MatchAllDocsQuery.INSTANCE, 1, new Sort(intSortOnIntRangeField))));
        // assert that when sort optimization is disabled we can use INT sort on intRange field
        intSortOnIntRangeField.SetOptimizeSortWithIndexedData(false);
        searcher.Search(MatchAllDocsQuery.INSTANCE, 1, new Sort(intSortOnIntRangeField));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxDocVisited()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(10000);
        long offset = 100 + Random().NextInt(100);
        long smallestValue = 50 + Random().NextInt(50);
        bool flushed = false;
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("my_field", i + offset));
            doc.Add(new LongPoint("my_field", i + offset));
            writer.AddDocument(doc);
            if (i >= 5000 && flushed == false)
            {
                flushed = true;
                writer.Flush();
                // Index the smallest value to the first slot of the second segment
                doc = new Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("my_field", smallestValue));
                doc.Add(new LongPoint("my_field", smallestValue));
                writer.AddDocument(doc);
            }
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        SortField sortField = new SortField("my_field", SortField.Type.LONG);
        TopFieldDocs topDocs = AssertSearchHits(reader, new Sort(sortField), 1 + Random().NextInt(100), null);
        FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[0]);
        AssertEquals(smallestValue, ((long)(fieldDoc.fields.GetValue(0))).IntValue());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomLong()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        IList<long> seqNos = new List<long>();
        int limit = TEST_NIGHTLY ? 10000 : 1000;
        int iterations = limit + Random().NextInt(limit);
        long seqNoGenerator = Random().NextInt(1000);
        for (long i = 0; i < iterations; i++)
        {
            int copies = Random().NextInt(100) <= 5 ? 1 : 1 + Random().NextInt(5);
            for (int j = 0; j < copies; j++)
            {
                seqNos.Add(seqNoGenerator);
            }

            seqNos.Add(seqNoGenerator);
            seqNoGenerator++;
            if (Random().NextInt(100) <= 5)
            {
                seqNoGenerator += Random().NextInt(10);
            }
        }

        Collections.Shuffle(seqNos, Random());
        int pendingDocs = 0;
        foreach (long seqNo in seqNos)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("seq_no", seqNo));
            doc.Add(new LongPoint("seq_no", seqNo));
            writer.AddDocument(doc);
            pendingDocs++;
            if (pendingDocs > 500 && Random().NextInt(100) <= 5)
            {
                pendingDocs = 0;
                writer.Flush();
            }
        }

        bool reverse = Random().NextBoolean();
        writer.Flush();
        if (reverse == false)
        {
            seqNos.Sort(WrapperUtils.Create((long l, long r) => l.CompareTo(r)));
        }
        else
        {
            seqNos.Sort(Collections.ReverseOrder<long>());
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        SortField sortField = new SortField("seq_no", SortField.Type.LONG, reverse);
        int visitedHits = 0;
        FieldDoc after = null;
        // test page search
        while (visitedHits < seqNos.Count)
        {
            int batch = 1 + Random().NextInt(100);
            Query query = Random().NextBoolean() ? MatchAllDocsQuery.INSTANCE : LongPoint.NewRangeQuery("seq_no", 0, long.MaxValue);
            TopDocs subtopDocs = AssertSearchHits(reader, query, new Sort(sortField), batch, after);
            int expectedHits = Math.Min(seqNos.Count - visitedHits, batch);
            AssertEquals(expectedHits, subtopDocs.scoreDocs.Length);
            after = (FieldDoc)(subtopDocs.scoreDocs[expectedHits - 1]);
            for (int i = 0; i < subtopDocs.scoreDocs.Length; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(subtopDocs.scoreDocs[i]);
                long expectedSeqNo = seqNos[visitedHits];
                AssertEquals(expectedSeqNo, ((long)(fieldDoc.fields.GetValue(0))).IntValue());
                visitedHits++;
            }
        }

        // test search
        int numHits = 1 + Random().NextInt(100);
        TopDocs topDocs = AssertSearchHits(reader, new Sort(sortField), numHits, after);
        for (int i = 0; i < topDocs.scoreDocs.Length; i++)
        {
            long expectedSeqNo = seqNos[i];
            FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
            AssertEquals(expectedSeqNo, ((long)(fieldDoc.fields.GetValue(0))).IntValue());
        }

        reader.Dispose();
        dir.Dispose();
    }

    // Test that sort on sorted numeric field without sort optimization and
    // with sort optimization produce the same results
    public virtual void TestSortOptimizationOnSortedNumericField()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(5000);
        for (int i = 0; i < numDocs; ++i)
        {
            int value = Random().NextInt();
            int value2 = Random().NextInt();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new LongField("my_field", value, Field.Store.NO));
            doc.Add(new LongField("my_field", value2, Field.Store.NO));
            writer.AddDocument(doc);
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        SortedNumericSelector.Type type = RandomPicks.RandomFrom(Random(), Enum.GetValues<SortedNumericSelector.Type>());
        bool reverse = Random().NextBoolean();
        SortField sortField = LongField.NewSortField("my_field", reverse, type);
        sortField.SetOptimizeSortWithIndexedData(false);
        // sort without sort optimization
        Sort sort = new Sort(sortField);
        SortField sortField2 = LongField.NewSortField("my_field", reverse, type);
        // sort with sort optimization
        Sort sort2 = new Sort(sortField2);
        long expectedCollectedHits = 0;
        long collectedHits = 0;
        long collectedHits2 = 0;
        int visitedHits = 0;
        FieldDoc after = null;
        while (visitedHits < numDocs)
        {
            int batch = 1 + Random().NextInt(100);
            int expectedHits = Math.Min(numDocs - visitedHits, batch);
            TopDocs topDocs = AssertSearchHits(reader, sort, batch, after);
            ScoreDoc[] scoreDocs = topDocs.scoreDocs;
            TopDocs topDocs2 = AssertSearchHits(reader, sort2, batch, after);
            ScoreDoc[] scoreDocs2 = topDocs2.scoreDocs;
            // assert that the resulting hits are the same
            AssertEquals(expectedHits, topDocs.scoreDocs.Length);
            AssertEquals(topDocs.scoreDocs.Length, topDocs2.scoreDocs.Length);
            for (int i = 0; i < scoreDocs.Length; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(scoreDocs[i]);
                FieldDoc fieldDoc2 = (FieldDoc)(scoreDocs2[i]);
                AssertEquals(fieldDoc.fields.GetValue(0), fieldDoc2.fields.GetValue(0));
                AssertEquals(fieldDoc.doc, fieldDoc2.doc);
                visitedHits++;
            }

            expectedCollectedHits += numDocs;
            collectedHits += topDocs.totalHits.value;
            collectedHits2 += topDocs2.totalHits.value;
            after = (FieldDoc)(scoreDocs[expectedHits - 1]);
        }

        AssertEquals(visitedHits, numDocs);
        AssertEquals(expectedCollectedHits, collectedHits);
        // assert that the second sort with optimization collected less or equal hits
        AssertTrue(collectedHits >= collectedHits2);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointsPrunesOnSegmentEntry()
    {
        TestPrunesOnSegmentEntry(TestUtil.GetDefaultCodec(), 2048, ((field, value) => ListUtils.Of<IndexableField>(new LongPoint(field, value), new NumericDocValuesField(field, value))));
    }

    public virtual void TestDVSkipperPrunesOnSegmentEntry()
    {
        TestPrunesOnSegmentEntry(TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(16)), 16, ((field, value) => ListUtils.Of<IndexableField>(NumericDocValuesField.IndexedField(field, value))));
    }

    /// <summary>
    /// Test that CompetitiveDISIBuilder enables pruning from the very start of a subsequent segment.
    /// </summary>
    private void TestPrunesOnSegmentEntry(Codec codec, int blockSize, Func<string, int, IList<IndexableField>> fieldsBuilder)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig().SetCodec(codec).SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        int numHits = 5;
        int docsInFirstSegment = numHits * 2;
        for (int i = 0; i < docsInFirstSegment; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (IndexableField f in fieldsBuilder.Apply("my_field", i))
                doc.Add(f);
            writer.AddDocument(doc);
        }

        writer.Flush();
        // Many non-competitive values followed by one block of competitive values, so that pruning
        // must be established on segment entry to skip the non-competitive docs.
        int nonCompetitiveBlocks = 20;
        int docsInNonCompetitiveBlocks = nonCompetitiveBlocks * blockSize;
        for (int i = 0; i < docsInNonCompetitiveBlocks; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (IndexableField f in fieldsBuilder.Apply("my_field", 1000 + i))
                doc.Add(f);
            writer.AddDocument(doc);
        }

        for (int i = 0; i < blockSize; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            foreach (IndexableField f in fieldsBuilder.Apply("my_field", i))
                doc.Add(f);
            writer.AddDocument(doc);
        }

        writer.Flush();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        AssertEquals(2, reader.Leaves().Count);
        SortField sortField = new SortField("my_field", SortField.Type.LONG);
        IndexSearcher searcher = new IndexSearcher(reader);
        TopFieldDocs topDocs = searcher.Search(MatchAllDocsQuery.INSTANCE, new TopFieldCollectorManager(new Sort(sortField), numHits, 1));
        AssertEquals(numHits, topDocs.scoreDocs.Length);
        int totalDocs = docsInFirstSegment + docsInNonCompetitiveBlocks + blockSize;
        AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, totalDocs);
        reader.Dispose();
        dir.Dispose();
    }

    private void AssertNonCompetitiveHitsAreSkipped(long collectedHits, long numDocs)
    {
        if (collectedHits >= numDocs)
        {
            Fail("Expected some non-competitive hits are skipped; got collected_hits=" + collectedHits + " num_docs=" + numDocs);
        }
    }

    public virtual void TestStringSortOptimizationBasedPostings()
    {
        TestStringSortOptimization(((field, value) => new KeywordField(field, value, Field.Store.NO)));
    }

    public virtual void TestStringSortOptimizationBasedDVSkipper()
    {
        TestStringSortOptimization(SortedDocValuesField.IndexedField);
    }

    private void TestStringSortOptimization(Func<string, BytesRef, IndexableField> fieldsBuilder)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            // Random values that roughly correlate with index order, to make skipper implementation
            // useful
            BytesRef value = new BytesRef(Convert.ToString(Random().NextInt(i, i + 20)));
            doc.Add(fieldsBuilder.Apply("my_field", value));
            writer.AddDocument(doc);
            // multiple segments
            if (i == 7000)
                writer.Flush();
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        DoTestStringSortOptimization(reader);
        DoTestStringSortOptimizationDisabled(reader);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestStringSortOptimizationWithMissingValuesBasedPostings()
    {
        TestStringSortOptimizationWithMissingValues(((field, value) => new KeywordField(field, value, Field.Store.NO)));
    }

    public virtual void TestStringSortOptimizationWithMissingValuesBasedDVSkipper()
    {
        TestStringSortOptimizationWithMissingValues(SortedDocValuesField.IndexedField);
    }

    private void TestStringSortOptimizationWithMissingValues(Func<string, BytesRef, IndexableField> fieldsBuilder)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        // Larger number of documents as some of them are missing values and we still want
        // to have multiple skipper blocks of 4096 entries.
        int numDocs = AtLeast(30000);
        // one segment with all values missing to start with
        writer.AddDocument(new Lucene.Document.Document());
        for (int i = 0; i < numDocs - 2; ++i)
        {
            // multiple segments
            if (i == 7000)
                writer.Flush();
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (Random().NextInt(2) == 0)
            {
                // Random values that roughly correlate with index order, to make skipper implementation
                // useful
                BytesRef value = new BytesRef(Convert.ToString(Random().NextInt(i, i + 20)));
                doc.Add(fieldsBuilder.Apply("my_field", value));
            }

            writer.AddDocument(doc);
        }

        writer.Flush();
        // And one empty segment with all values missing to finish with
        writer.AddDocument(new Lucene.Document.Document());
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        DoTestStringSortOptimization(reader);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestStringSortOptimizationFieldMissingInSegmentBasedPostings()
    {
        TestStringSortOptimizationFieldMissingInSegment(((field, value) => new KeywordField(field, value, Field.Store.NO)));
    }

    public virtual void TestStringSortOptimizationFieldMissingInSegmentBasedDVSkipper()
    {
        TestStringSortOptimizationFieldMissingInSegment(SortedDocValuesField.IndexedField);
    }

    /// <summary>
    /// Test that when a segment doesn't contain the sort field at all (fieldInfo == null), the
    /// optimization still works. All docs in such a segment have missing values, and when missing
    /// values are non-competitive the entire segment should be skippable.
    /// </summary>
    private void TestStringSortOptimizationFieldMissingInSegment(Func<string, BytesRef, IndexableField> fieldsBuilder)
    {
        Lucene.Store.Directory dir = NewDirectory();
        // Use NoMergePolicy to ensure we have deterministic segment geometry
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE));
        // First segment: a small number of docs with the keyword field, enough to fill the top-N queue.
        int docsWithField = 20;
        for (int i = 0; i < docsWithField; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(fieldsBuilder.Apply("my_field", new BytesRef(Convert.ToString(i))));
            writer.AddDocument(doc);
        }

        writer.Flush();
        // Second segment: many docs WITHOUT the keyword field. The field doesn't exist in this
        // segment's FieldInfos at all, so every doc has a missing value for the sort field.
        int docsWithoutField = AtLeast(10000);
        for (int i = 0; i < docsWithoutField; i++)
        {
            writer.AddDocument(new Lucene.Document.Document());
        }

        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        int numDocs = docsWithField + docsWithoutField;
        int numHits = 5;
        {
            // ascending sort with missing-last: once the queue fills from the first segment,
            // all docs in the second segment have non-competitive missing values and should be skipped
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN, SortField.STRING_LAST);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // descending sort with missing-last
            SortField sortField = KeywordField.NewSortField("my_field", true, SortedSetSelector.Type.MIN, SortField.STRING_LAST);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            sortField.SetOptimizeSortWithIndexedData(false);
            sort = new Sort(sortField);
            TopDocs unpruned = AssertSearchHits(reader, sort, numHits, null);
            CheckHits.CheckEqual(MatchAllDocsQuery.INSTANCE, topDocs.scoreDocs, unpruned.scoreDocs);
        }

        {
            // descending sort with missing-first: once the queue fills from the first segment,
            // all docs in the second segment have non-competitive missing values and should be skipped
            SortField sortField = KeywordField.NewSortField("my_field", true, SortedSetSelector.Type.MIN, SortField.STRING_FIRST);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // ascending sort with missing-first
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN, SortField.STRING_FIRST);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
            sortField.SetOptimizeSortWithIndexedData(false);
            sort = new Sort(sortField);
            TopDocs unpruned = AssertSearchHits(reader, sort, numHits, null);
            CheckHits.CheckEqual(MatchAllDocsQuery.INSTANCE, topDocs.scoreDocs, unpruned.scoreDocs);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// GITHUB#12370: when the sort field is missing from the whole index (not just one segment) and
    /// the sort has no tie breaker, all documents tie on the missing value, so once the top-N queue is
    /// full the remaining documents are non-competitive and must be skipped rather than fully
    /// collected.
    /// </summary>
    public virtual void TestStringSortOptimizationFieldMissingInWholeIndex()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());

        // None of the documents index the sort field, so it is absent from every segment's FieldInfos.
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("other", Convert.ToString(i), Field.Store.NO));
            writer.AddDocument(doc);
        }

        DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        int numHits = 5;

        { // ascending, sort-missing-first (the default for SortedSetSortField): missing is the best
            // value, but with no tie breaker a second missing value can never displace one already in the
            // queue, so the tail should be skipped.
            SortField sortField = new SortedSetSortField("field_does_not_exist", false);
            TopDocs topDocs = AssertSearchHits(reader, new Sort(sortField), numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        { // descending, sort-missing-first
            SortField sortField = new SortedSetSortField("field_does_not_exist", true);
            TopDocs topDocs = AssertSearchHits(reader, new Sort(sortField), numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// GITHUB#12370: every document carries the SAME single value for the sort field, so with no tie
    /// breaker they all compare equal and the tail is non-competitive once the queue is full, exactly
    /// as when the field is missing from every segment.
    /// </summary>
    public virtual void TestStringSortOptimizationSingleValueInWholeIndex()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new SortedDocValuesField("field", new BytesRef("the only value")));
            doc.Add(new StringField("field", "the only value", Field.Store.NO));
            doc.Add(new StringField("other", Convert.ToString(i), Field.Store.NO));
            writer.AddDocument(doc);
        }

        DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        int numHits = 5;

        { // ascending
            SortField sortField = new SortField("field", SortField.Type.STRING, false);
            TopDocs topDocs = AssertSearchHits(reader, new Sort(sortField), numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        { // descending
            SortField sortField = new SortField("field", SortField.Type.STRING, true);
            TopDocs topDocs = AssertSearchHits(reader, new Sort(sortField), numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// GITHUB#12370, the remaining case: the sort field DOES exist and some documents have a value,
    /// but with sort-missing-first the top-N queue fills entirely with missing values. With no tie
    /// breaker a further missing value cannot displace one already in the queue, so the tail must be
    /// skipped.
    /// </summary>
    public virtual void TestStringSortOptimizationQueueAllMissingSortMissingFirst()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());

        // Most documents lack the sort field, a few carry a value, so the field is present in
        // FieldInfos but not dense -- unlike the missing-from-the-whole-index case above.
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (i % 1000 == 0)
            {
                doc.Add(new SortedDocValuesField("field", new BytesRef("value" + i)));
                doc.Add(new StringField("field", "value" + i, Field.Store.NO));
            }

            doc.Add(new StringField("other", Convert.ToString(i), Field.Store.NO));
            writer.AddDocument(doc);
        }

        DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        int numHits = 5;

        // sortMissingFirst ascending: missing sorts best, so the queue is all-missing once full.
        SortField sortField = new SortField("field", SortField.Type.STRING, false, SortField.STRING_FIRST);
        TopDocs topDocs = AssertSearchHits(reader, new Sort(sortField), numHits, null);
        AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);

        reader.Dispose();
        dir.Dispose();
    }

    private void DoTestStringSortOptimization(Lucene.Index.DirectoryReader reader)
    {
        int numDocs = reader.NumDocs();
        int numHits = 5;
        {
            // simple ascending sort
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN, SortField.STRING_LAST);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSort(reader, sort, numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // simple descending sort
            SortField sortField = KeywordField.NewSortField("my_field", true, SortedSetSelector.Type.MIN, SortField.STRING_FIRST);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSort(reader, sort, numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // ascending sort that returns missing values first
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN, SortField.STRING_FIRST);
            Sort sort = new Sort(sortField);
            AssertSort(reader, sort, numHits, null);
        }

        {
            // descending sort that returns missing values last
            SortField sortField = KeywordField.NewSortField("my_field", true, SortedSetSelector.Type.MIN, SortField.STRING_LAST);
            Sort sort = new Sort(sortField);
            AssertSort(reader, sort, numHits, null);
        }

        {
            // paging ascending sort with after
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN, SortField.STRING_LAST);
            Sort sort = new Sort(sortField);
            BytesRef afterValue = new BytesRef(Random().NextBoolean() ? "23" : "230000000");
            FieldDoc after = new FieldDoc(2, float.NaN, new object[] { afterValue });
            TopDocs topDocs = AssertSort(reader, sort, numHits, after);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // paging descending sort with after
            SortField sortField = KeywordField.NewSortField("my_field", true, SortedSetSelector.Type.MIN, SortField.STRING_FIRST);
            Sort sort = new Sort(sortField);
            BytesRef afterValue = new BytesRef(Random().NextBoolean() ? "17" : "170000000");
            FieldDoc after = new FieldDoc(2, float.NaN, new object[] { afterValue });
            TopDocs topDocs = AssertSort(reader, sort, numHits, after);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // paging ascending sort with after that returns missing values first
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN, SortField.STRING_FIRST);
            Sort sort = new Sort(sortField);
            BytesRef afterValue = new BytesRef(Random().NextBoolean() ? "23" : "230000000");
            FieldDoc after = new FieldDoc(2, float.NaN, new object[] { afterValue });
            TopDocs topDocs = AssertSort(reader, sort, numHits, after);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // paging descending sort with after that returns missing values first
            SortField sortField = KeywordField.NewSortField("my_field", true, SortedSetSelector.Type.MIN, SortField.STRING_LAST);
            Sort sort = new Sort(sortField);
            BytesRef afterValue = new BytesRef(Random().NextBoolean() ? "17" : "170000000");
            FieldDoc after = new FieldDoc(2, float.NaN, new object[] { afterValue });
            TopDocs topDocs = AssertSort(reader, sort, numHits, after);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // test that if there is the secondary sort on _score, hits are still skipped
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN, SortField.STRING_LAST);
            Sort sort = new Sort(sortField, FIELD_SCORE);
            TopDocs topDocs = AssertSort(reader, sort, numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.value, numDocs);
        }

        {
            // test that if string field is a secondary sort, no optimization is run
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN, SortField.STRING_LAST);
            Sort sort = new Sort(FIELD_SCORE, sortField);
            TopDocs topDocs = AssertSort(reader, sort, numHits, null);
            AssertEquals(topDocs.totalHits.value, numDocs); // assert that all documents were collected => optimization was not run
        }
    }

    public virtual void DoTestStringSortOptimizationDisabled(Lucene.Index.DirectoryReader reader)
    {
        SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN, SortField.STRING_LAST);
        sortField.SetOptimizeSortWithIndexedData(false);
        Sort sort = new Sort(sortField);
        int numDocs = reader.NumDocs();
        int numHits = 5;
        TopDocs topDocs = AssertSearchHits(reader, sort, numHits, null);
        AssertEquals(numDocs, topDocs.totalHits.value);
    }

    private TopDocs AssertSort(Lucene.Index.DirectoryReader reader, Sort sort, int n, FieldDoc after)
    {
        TopDocs topDocs = AssertSearchHits(reader, sort, n, after);
        SortField[] sortField2 = ArrayUtil.GrowExact(sort.GetSort(), sort.GetSort().Length + 1);
        // A secondary sort on reverse doc ID is the best way to catch bugs if the comparator filters
        // too aggressively
        sortField2[sortField2.Length - 1] = new SortField(null, SortField.Type.DOC, true);
        FieldDoc after2 = null;
        if (after != null)
        {
            object[] afterFields2 = ArrayUtil.GrowExact((object[])after.fields, after.fields.Length + 1);
            afterFields2[afterFields2.Length - 1] = int.MaxValue;
            after2 = new FieldDoc(after.doc, after.score, afterFields2);
        }

        AssertSearchHits(reader, new Sort(sortField2), n, after2);
        return topDocs;
    }

    private TopFieldDocs AssertSearchHits(Lucene.Index.DirectoryReader reader, Sort sort, int n, FieldDoc after)
    {
        return AssertSearchHits(reader, MatchAllDocsQuery.INSTANCE, sort, n, after);
    }

    private TopFieldDocs AssertSearchHits(Lucene.Index.DirectoryReader reader, Query query, Sort sort, int n, FieldDoc after)
    {
        // single threaded and no bulk-scoring optimizations so that the total hit count is
        // deterministic and can be reasoned about
        IndexSearcher searcher = new ScorerIndexSearcher(reader);
        searcher.SetQueryCache(null);
        TopFieldDocs optimizedTopDocs = searcher.Search(query, new TopFieldCollectorManager(sort, n, after, n));
        if (query is MatchAllDocsQuery)
        {
            // Searcher that hides index structures to force a linear scan of the sort fields, and make
            // sure that the same hits are returned
            // We can only do that on a MatchAllDocsQuery, otherwise the query won't have data structures
            // to operate on :)
            IndexSearcher unoptimizedSearcher = NewSearcher(new NoIndexDirectoryReader(reader), true, true, false);
            unoptimizedSearcher.SetQueryCache(null);
            TopFieldDocs unoptimizedTopDocs = unoptimizedSearcher.Search(query, new TopFieldCollectorManager(sort, n, after, n));
            CheckHits.CheckEqual(query, unoptimizedTopDocs.scoreDocs, optimizedTopDocs.scoreDocs);
        }

        // Use the random searcher in combination with DummyMatchAllDocsQuery to make sure we test the
        // behavior when the bulk scorer reads ahead
        Query randomQuery;
        if (query is MatchAllDocsQuery)
        {
            randomQuery = new ReadAheadMatchAllDocsQuery();
        }
        else
        {
            randomQuery = query;
        }

        // Random IndexSearcher to make sure that enabling threading and bulk-scoring optimizations
        // doesn't affect the returned hits
        IndexSearcher randomSearcher = NewSearcher(reader);
        randomSearcher.SetQueryCache(null);
        TopFieldDocs randomTopDocs = randomSearcher.Search(randomQuery, new TopFieldCollectorManager(sort, n, after, n));
        CheckHits.CheckEqual(query, optimizedTopDocs.scoreDocs, randomTopDocs.scoreDocs);
        return optimizedTopDocs;
    }

    private sealed class NoIndexDirectoryReader : FilterDirectoryReader
    {
        public NoIndexDirectoryReader(Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper())
        {
        }

        private sealed class AnonymousLuceneIndexFilterDirectoryReaderSubReaderWrapper : Lucene.Index.FilterDirectoryReader.SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                return new NoIndexLeafReader(reader);
            }
        }

        protected override Lucene.Index.DirectoryReader DoWrapDirectoryReader(Lucene.Index.DirectoryReader @in)
        {
            throw new NotSupportedException();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }

    private sealed class NoIndexLeafReader : FilterLeafReader
    {
        internal NoIndexLeafReader(LeafReader @in) : base(@in)
        {
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return null;
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }

        public override Terms Terms(string field)
        {
            return null;
        }

        public override PointValues GetPointValues(string field)
        {
            return null;
        }

        public override FieldInfos GetFieldInfos()
        {
            FieldInfo[] newInfos = new FieldInfo[base.GetFieldInfos().Count()];
            int i = 0;
            foreach (FieldInfo fi in base.GetFieldInfos())
            {
                FieldInfo noIndexFI = new FieldInfo(fi.name, fi.number, false, false, false, IndexOptions.NONE, fi.GetDocValuesType(), fi.DocValuesSkipIndexType(), fi.GetDocValuesGen(), fi.Attributes(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.DOT_PRODUCT, fi.IsSoftDeletesField(), fi.IsParentField());
                newInfos[i] = noIndexFI;
                i++;
            }

            return new FieldInfos(newInfos);
        }
    }
}
