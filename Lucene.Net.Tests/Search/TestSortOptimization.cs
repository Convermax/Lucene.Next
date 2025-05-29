using static Org.Apache.Lucene.Search.SortField;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestSortOptimization : LuceneTestCase
{
    public virtual void TestLongSortOptimization()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("my_field", i));
            doc.Add(new LongPoint("my_field", i));
            writer.AddDocument(doc);
            // two segments
            if (i == 7000)
                writer.Flush();
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        // single threaded so totalHits is deterministic
        IndexSearcher searcher = NewSearcher(reader, true, true, false);
        SortField sortField = new SortField("my_field", SortField.Type.LONG);
        Sort sort = new Sort(sortField);
        int numHits = 3;
        int totalHitsThreshold = 3;
        {
            // simple sort
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(i, ((long)(fieldDoc.fields[0])).IntValue());
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // paging sort with after
            long afterValue = 2;
            FieldDoc after = new FieldDoc(2, Float.NaN, new long[] { afterValue });
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, after, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(afterValue + 1 + i, fieldDoc.fields[0]);
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // test that if there is the secondary sort on _score, scores are filled correctly
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(new Sort(sortField, FIELD_SCORE), numHits, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(i, ((long)(fieldDoc.fields[0])).IntValue());
                float score = (float)(fieldDoc.fields[1]);
                AssertEquals(1.0, score, 0.001);
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // test that if numeric field is a secondary sort, no optimization is run
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(new Sort(FIELD_SCORE, sortField), numHits, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertEquals(topDocs.totalHits.Value(), numDocs); // assert that all documents were collected => optimization was not run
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(100);
        // my_field is not indexed with points
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("my_field", i));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        // single threaded so totalHits is deterministic
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean(), false);
        SortField sortField = new SortField("my_field", SortField.Type.LONG);
        Sort sort = new Sort(sortField);
        int numHits = 3;
        int totalHitsThreshold = 3;
        TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, totalHitsThreshold);
        TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
        AssertEquals(topDocs.scoreDocs.Length, numHits); // sort still works and returns expected number of docs
        for (int i = 0; i < numHits; i++)
        {
            FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
            // returns expected values
            AssertEquals(i, ((long)(fieldDoc.fields[0])).IntValue());
        }

        AssertEquals(topDocs.totalHits.Value(), numDocs); // assert that all documents were collected => optimization was not run
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortOptimizationWithMissingValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            if ((i % 500) != 0)
            {
                // miss values on every 500th document
                doc.Add(new NumericDocValuesField("my_field", i));
                doc.Add(new LongPoint("my_field", i));
            }

            writer.AddDocument(doc);
            // two segments
            if (i == 7000)
                writer.Flush();
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        // single threaded so totalHits is deterministic
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean(), false);
        int numHits = 3;
        int totalHitsThreshold = 3;
        {
            // test that optimization is run when missing value setting of SortField is competitive with
            // Puring.GREATER_THAN_OR_EQUAL_TO
            SortField sortField = new SortField("my_field", SortField.Type.LONG);
            // set a competitive missing value
            sortField.SetMissingValue(0L);
            Sort sort = new Sort(sortField);
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // test that optimization is not run when missing value setting of SortField is competitive
            // with Puring.SKIP
            SortField sortField1 = new SortField("my_field1", SortField.Type.LONG);
            SortField sortField2 = new SortField("my_field2", SortField.Type.LONG);
            // set a competitive missing value
            sortField1.SetMissingValue(0L);
            // set a competitive missing value
            sortField2.SetMissingValue(0L);
            Sort sort = new Sort(sortField1, sortField2);
            CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(sort, numHits, null, totalHitsThreshold, true);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), manager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertEquals(topDocs.totalHits.Value(), numDocs); // assert that all documents were collected => optimization was not run
        }

        {
            // test that optimization is run when missing value setting of SortField is NOT competitive
            SortField sortField = new SortField("my_field", SortField.Type.LONG);
            // set a NON competitive missing value
            sortField.SetMissingValue(100L);
            Sort sort = new Sort(sortField);
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // test that optimization is not run when missing value setting of SortField is competitive
            // with after on asc order
            long afterValue = long.MaxValue;
            int afterDocID = 10 + Random().NextInt(1000);
            FieldDoc after = new FieldDoc(afterDocID, Float.NaN, new long[] { afterValue });
            SortField sortField = new SortField("my_field", SortField.Type.LONG);
            // set a competitive missing value
            sortField.SetMissingValue(long.MaxValue);
            Sort sort = new Sort(sortField);
            CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(sort, numHits, after, totalHitsThreshold, true);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), manager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // test that optimization is not run when missing value setting of SortField is competitive
            // with after on desc order
            long afterValue = long.MaxValue;
            int afterDocID = 10 + Random().NextInt(1000);
            FieldDoc after = new FieldDoc(afterDocID, Float.NaN, new long[] { afterValue });
            SortField sortField = new SortField("my_field", SortField.Type.LONG, true);
            // set a competitive missing value
            sortField.SetMissingValue(long.MaxValue);
            Sort sort = new Sort(sortField);
            CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(sort, numHits, after, totalHitsThreshold, true);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), manager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // test that optimization is run when missing value setting of SortField is NOT competitive
            // with after on asc order
            long afterValue = 3L;
            FieldDoc after = new FieldDoc(3, Float.NaN, new long[] { afterValue });
            SortField sortField = new SortField("my_field", SortField.Type.LONG);
            sortField.SetMissingValue(2L);
            Sort sort = new Sort(sortField);
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, after, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(afterValue + 1 + i, fieldDoc.fields[0]);
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
            // expect to skip all but the first leaf in the BKD tree in the first segment as well as the
            // second segment
            // doc-0 has no target field, so we need to minus 1
            int expectedSkipped = (7001 - 512 - 1) + (numDocs - 7001);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs - expectedSkipped + 1);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNumericDocValuesOptimizationWithMissingValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        int numDocs = AtLeast(10000);
        int missValuesNumDocs = numDocs / 2;
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            if (i <= missValuesNumDocs)
            {
            }
            else
            {
                doc.Add(new NumericDocValuesField("my_field", i));
                doc.Add(new LongPoint("my_field", i));
            }

            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        // single threaded so totalHits is deterministic
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean(), false);
        int numHits = 3;
        int totalHitsThreshold = 3;
        TopDocs topDocs1;
        TopDocs topDocs2;
        {
            // Test that optimization is run with NumericDocValues when missing value is NOT competitive
            SortField sortField = new SortField("my_field", SortField.Type.LONG, true);
            // missing value is not competitive
            sortField.SetMissingValue(0L);
            Sort sort = new Sort(sortField);
            CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(sort, numHits, null, totalHitsThreshold, true);
            topDocs1 = searcher.Search(new MatchAllDocsQuery(), manager);
            AssertNonCompetitiveHitsAreSkipped(topDocs1.totalHits.Value(), numDocs);
        }

        {
            // Test that sort on sorted numeric field without sort optimization and with sort optimization
            // produce the same results
            SortField sortField = new SortField("my_field", SortField.Type.LONG, true);
            // missing value is not competitive
            sortField.SetMissingValue(0L);
            Sort sort = new Sort(sortField);
            sortField.SetOptimizeSortWithPoints(false);
            CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(sort, numHits, null, totalHitsThreshold, true);
            topDocs2 = searcher.Search(new MatchAllDocsQuery(), manager);
            // assert that the resulting hits are the same
            AssertEquals(topDocs1.scoreDocs.Length, topDocs2.scoreDocs.Length);
            AssertEquals(topDocs1.scoreDocs.Length, numHits);
            ScoreDoc[] scoreDocs1 = topDocs1.scoreDocs;
            ScoreDoc[] scoreDocs2 = topDocs2.scoreDocs;
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(scoreDocs1[i]);
                FieldDoc fieldDoc2 = (FieldDoc)(scoreDocs2[i]);
                AssertEquals(fieldDoc.fields[0], fieldDoc2.fields[0]);
                AssertEquals(fieldDoc.doc, fieldDoc2.doc);
            }

            AssertTrue(topDocs1.totalHits.Value() < topDocs2.totalHits.Value());
        }

        {
            // Test that we can't do optimization via NumericDocValues when there are multiple comparators
            SortField sortField1 = new SortField("my_field", SortField.Type.LONG, true);
            SortField sortField2 = new SortField("other", SortField.Type.LONG, true);
            // missing value is not competitive
            sortField1.SetMissingValue(0L);
            // missing value is not competitive
            sortField2.SetMissingValue(0L);
            Sort multiSorts = new Sort(new SortField[] { sortField1, sortField2 });
            CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(multiSorts, numHits, null, totalHitsThreshold, true);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), manager);
            // can't optimization with NumericDocValues when there are multiple comparators
            AssertEquals(topDocs.totalHits.Value(), numDocs);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortOptimizationEqualValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        int numDocs = AtLeast(TEST_NIGHTLY ? 50000 : 10000);
        for (int i = 1; i <= numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("my_field1", 100)); // all docs have the same value of my_field1
            doc.Add(new IntPoint("my_field1", 100));
            doc.Add(new NumericDocValuesField("my_field2", numDocs - i)); // diff values for the field my_field2
            writer.AddDocument(doc);
            // if there is only one segment, we could test that totalHits must always equal (numHits + 1)
            // two segments
            if (i == 7000 && Random().NextBoolean())
                writer.Flush();
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        // single threaded so totalHits is deterministic
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean(), false);
        int numHits = 3;
        int totalHitsThreshold = 3;
        {
            // test that sorting on a single field with equal values uses the optimization with
            // GREATER_THAN_OR_EQUAL_TO
            SortField sortField = new SortField("my_field1", SortField.Type.INT);
            Sort sort = new Sort(sortField);
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(100, fieldDoc.fields[0]);
            }

            if (reader.Leaves().Count == 1)
            {
                // if segment size equals one, totalHits should always equals numHits plus 1
                AssertEquals(topDocs.totalHits.Value(), numHits + 1);
            }

            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // test that sorting on a single field with equal values and after parameter
            // use the optimization with GREATER_THAN_OR_EQUAL_TO
            int afterValue = 100;
            int afterDocID = 10 + Random().NextInt(1000);
            SortField sortField = new SortField("my_field1", SortField.Type.INT);
            Sort sort = new Sort(sortField);
            FieldDoc after = new FieldDoc(afterDocID, Float.NaN, new int[] { afterValue });
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, after, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(100, fieldDoc.fields[0]);
                AssertTrue(fieldDoc.doc > afterDocID);
            }

            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // test that sorting on main field with equal values + another field for tie breaks doesn't
            // use optimization with Pruning.GREATER_THAN
            SortField sortField1 = new SortField("my_field1", SortField.Type.INT);
            SortField sortField2 = new SortField("my_field2", SortField.Type.INT);
            Sort sort = new Sort(sortField1, sortField2);
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                // sort on 1st field as expected
                AssertEquals(100, fieldDoc.fields[0]);
                // sort on 2nd field as expected
                AssertEquals(i, fieldDoc.fields[1]);
            }

            AssertEquals(topDocs.scoreDocs.Length, numHits);
            AssertEquals(topDocs.totalHits.Value(), numDocs); // assert that all documents were collected => optimization was not run
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestFloatSortOptimization()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            float f = 1F * i;
            doc.Add(new FloatDocValuesField("my_field", f));
            doc.Add(new FloatPoint("my_field", i));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        // single threaded so totalHits is deterministic
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean(), false);
        SortField sortField = new SortField("my_field", SortField.Type.FLOAT);
        Sort sort = new Sort(sortField);
        int numHits = 3;
        int totalHitsThreshold = 3;
        {
            // simple sort
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(topDocs.scoreDocs.Length, numHits);
            for (int i = 0; i < numHits; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                AssertEquals(1F * i, fieldDoc.fields[0]);
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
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
        Org.Apache.Lucene.Store.Directory[] dirs = new Org.Apache.Lucene.Store.Directory[numIndices];
        IndexReader[] readers = new IndexReader[numIndices];
        for (int i = 0; i < numIndices; i++)
        {
            dirs[i] = NewDirectory();
            Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec());
            using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dirs[i], config))
            {
                for (int docID = 0; docID < numDocsInIndex; docID++)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new NumericDocValuesField("my_field", docID * numIndices + i));
                    writer.AddDocument(doc);
                }

                writer.Flush();
            }

            readers[i] = DirectoryReader.Open(dirs[i]);
        }

        int size = 7;
        int totalHitsThreshold = 7;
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
                // single threaded so totalHits is deterministic
                IndexSearcher searcher = NewSearcher(readers[i], Random().NextBoolean(), Random().NextBoolean(), false);
                TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, size, after, totalHitsThreshold);
                topDocs[i] = searcher.Search(new MatchAllDocsQuery(), collectorManager);
                for (int docID = 0; docID < topDocs[i].scoreDocs.Length; docID++)
                {
                    topDocs[i].scoreDocs[docID].shardIndex = i;
                }

                collectedDocs += topDocs[i].totalHits.Value();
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(150);
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            writer.AddDocument(doc);
            if ((i > 0) && (i % 50 == 0))
            {
                writer.Flush();
            }
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        // single threaded so totalHits is deterministic
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean(), false);
        int numHits = 10;
        int totalHitsThreshold = 10;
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
                TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, after, totalHitsThreshold);
                TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
                int expNumHits = (searchAfter >= (numDocs - numHits)) ? (numDocs - searchAfter - 1) : numHits;
                AssertEquals(expNumHits, topDocs.scoreDocs.Length);
                for (int i = 0; i < topDocs.scoreDocs.Length; i++)
                {
                    int expectedDocID = searchAfter + 1 + i;
                    AssertEquals(expectedDocID, topDocs.scoreDocs[i].doc);
                }

                AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
                AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
            }

            // sort by _doc + _score with search after should trigger optimization
            {
                Sort sort = new Sort(FIELD_DOC, FIELD_SCORE);
                FieldDoc after = new FieldDoc(searchAfter, Float.NaN, new object[] { searchAfter, 1.0F });
                TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, after, totalHitsThreshold);
                TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
                int expNumHits = (searchAfter >= (numDocs - numHits)) ? (numDocs - searchAfter - 1) : numHits;
                AssertEquals(expNumHits, topDocs.scoreDocs.Length);
                for (int i = 0; i < topDocs.scoreDocs.Length; i++)
                {
                    int expectedDocID = searchAfter + 1 + i;
                    AssertEquals(expectedDocID, topDocs.scoreDocs[i].doc);
                }

                AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
                AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
            }

            // sort by _doc desc should not trigger optimization
            {
                Sort sort = new Sort(new SortField(null, SortField.Type.DOC, true));
                FieldDoc after = new FieldDoc(searchAfter, Float.NaN, new int[] { searchAfter });
                TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, after, totalHitsThreshold);
                TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
                int expNumHits = (searchAfter < numHits) ? searchAfter : numHits;
                AssertEquals(expNumHits, topDocs.scoreDocs.Length);
                for (int i = 0; i < topDocs.scoreDocs.Length; i++)
                {
                    int expectedDocID = searchAfter - 1 - i;
                    AssertEquals(expectedDocID, topDocs.scoreDocs[i].doc);
                }

                // assert that all documents were collected
                AssertEquals(numDocs, topDocs.totalHits.Value());
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocSortOptimizationWithAfterCollectsAllDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(TEST_NIGHTLY ? 50000 : 5000);
        bool multipleSegments = Random().NextBoolean();
        int numDocsInSegment = numDocs / 10 + Random().NextInt(numDocs / 10);
        for (int i = 1; i <= numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            writer.AddDocument(doc);
            if (multipleSegments && (i % numDocsInSegment == 0))
            {
                writer.Flush();
            }
        }

        writer.Flush();
        IndexReader reader = DirectoryReader.Open(writer);
        IndexSearcher searcher = NewSearcher(reader);
        int visitedHits = 0;
        ScoreDoc after = null;
        while (visitedHits < numDocs)
        {
            int batch = 1 + Random().NextInt(500);
            Query query = new MatchAllDocsQuery();
            TopDocs topDocs = searcher.SearchAfter(after, query, batch, new Sort(FIELD_DOC));
            int expectedHits = Math.Min(numDocs - visitedHits, batch);
            AssertEquals(expectedHits, topDocs.scoreDocs.Length);
            after = topDocs.scoreDocs[expectedHits - 1];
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(100);
        int seg = 1;
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        // single threaded so totalHits is deterministic
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean(), false);
        int numHits = 3;
        int totalHitsThreshold = 3;
        Sort sort = new Sort(FIELD_DOC);
        // sort by _doc should skip all non-competitive documents
        {
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, totalHitsThreshold);
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), collectorManager);
            AssertEquals(numHits, topDocs.scoreDocs.Length);
            for (int i = 0; i < numHits; i++)
            {
                AssertEquals(i, topDocs.scoreDocs[i].doc);
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), 10);
        }

        // sort by _doc with a bool query should skip all non-competitive documents
        {
            TopFieldCollectorManager collectorManager = new TopFieldCollectorManager(sort, numHits, totalHitsThreshold);
            int lowerRange = 40;
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            bq.Add(LongPoint.NewRangeQuery("lf", lowerRange, long.MaxValue), BooleanClause.Occur.MUST);
            bq.Add(new TermQuery(new Term("tf", "seg1")), BooleanClause.Occur.MUST);
            TopDocs topDocs = searcher.Search(bq.Build(), collectorManager);
            AssertEquals(numHits, topDocs.scoreDocs.Length);
            StoredFields storedFields = searcher.StoredFields();
            for (int i = 0; i < numHits; i++)
            {
                Org.Apache.Lucene.Document.Document d = storedFields.Document(topDocs.scoreDocs[i].doc);
                AssertEquals(Convert.ToString(i + lowerRange), d["slf"]);
                AssertEquals("seg1", d["tf"]);
            }

            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.Relation());
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), 10);
        }

        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Test that sorting on _doc works correctly. This test goes through
    /// DefaultBulkSorter::scoreRange, where scorerIterator is BitSetIterator. As a conjunction of this
    /// BitSetIterator with DocComparator's iterator, we get BitSetConjunctionDISI.
    /// BitSetConjuctionDISI advances based on the DocComparator's iterator, and doesn't consider that
    /// its BitSetIterator may have advanced passed a certain doc.
    /// </summary>
    public virtual void TestDocSort()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = 4;
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new IntPoint("intField", 4));
        doc.Add(new NumericDocValuesField("intField", 4));
        doc.Add(new LongPoint("longField", 42));
        doc.Add(new NumericDocValuesField("longField", 42));
        doc.Add(new IntRange("intRange", new int[] { 1 }, new int[] { 10 }));
        doc.Add(new NumericDocValuesField("intRange", 4));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean());
        SortField longSortOnIntField = new SortField("intField", SortField.Type.LONG);
        AssertThrows(typeof(ArgumentException), (() => searcher.Search(new MatchAllDocsQuery(), 1, new Sort(longSortOnIntField))));
        // assert that when sort optimization is disabled we can use LONG sort on int field
        longSortOnIntField.SetOptimizeSortWithIndexedData(false);
        searcher.Search(new MatchAllDocsQuery(), 1, new Sort(longSortOnIntField));
        SortField intSortOnLongField = new SortField("longField", SortField.Type.INT);
        AssertThrows(typeof(ArgumentException), (() => searcher.Search(new MatchAllDocsQuery(), 1, new Sort(intSortOnLongField))));
        // assert that when sort optimization is disabled we can use INT sort on long field
        intSortOnLongField.SetOptimizeSortWithIndexedData(false);
        searcher.Search(new MatchAllDocsQuery(), 1, new Sort(intSortOnLongField));
        SortField intSortOnIntRangeField = new SortField("intRange", SortField.Type.INT);
        AssertThrows(typeof(ArgumentException), (() => searcher.Search(new MatchAllDocsQuery(), 1, new Sort(intSortOnIntRangeField))));
        // assert that when sort optimization is disabled we can use INT sort on intRange field
        intSortOnIntRangeField.SetOptimizeSortWithIndexedData(false);
        searcher.Search(new MatchAllDocsQuery(), 1, new Sort(intSortOnIntRangeField));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestMaxDocVisited()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(10000);
        long offset = 100 + Random().NextInt(100);
        long smallestValue = 50 + Random().NextInt(50);
        bool flushed = false;
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("my_field", i + offset));
            doc.Add(new LongPoint("my_field", i + offset));
            writer.AddDocument(doc);
            if (i >= 5000 && flushed == false)
            {
                flushed = true;
                writer.Flush();
                // Index the smallest value to the first slot of the second segment
                doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new NumericDocValuesField("my_field", smallestValue));
                doc.Add(new LongPoint("my_field", smallestValue));
                writer.AddDocument(doc);
            }
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean());
        SortField sortField = new SortField("my_field", SortField.Type.LONG);
        TopFieldDocs topDocs = searcher.Search(new MatchAllDocsQuery(), 1 + Random().NextInt(100), new Sort(sortField));
        FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[0]);
        AssertEquals(smallestValue, ((long)(fieldDoc.fields[0])).IntValue());
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomLong()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        IList<long> seqNos = new List();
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
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
            seqNos.Sort(@long.Compare());
        }
        else
        {
            seqNos.Sort(Collections.ReverseOrder());
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean());
        SortField sortField = new SortField("seq_no", SortField.Type.LONG, reverse);
        int visitedHits = 0;
        ScoreDoc after = null;
        // test page search
        while (visitedHits < seqNos.Count)
        {
            int batch = 1 + Random().NextInt(100);
            Query query = Random().NextBoolean() ? new MatchAllDocsQuery() : LongPoint.NewRangeQuery("seq_no", 0, long.MaxValue);
            TopDocs topDocs = searcher.SearchAfter(after, query, batch, new Sort(sortField));
            int expectedHits = Math.Min(seqNos.Count - visitedHits, batch);
            AssertEquals(expectedHits, topDocs.scoreDocs.Length);
            after = topDocs.scoreDocs[expectedHits - 1];
            for (int i = 0; i < topDocs.scoreDocs.Length; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
                long expectedSeqNo = seqNos[visitedHits];
                AssertEquals(expectedSeqNo, ((long)(fieldDoc.fields[0])).IntValue());
                visitedHits++;
            }
        }

        // test search
        int numHits = 1 + Random().NextInt(100);
        CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(new Sort(sortField), numHits, null, numHits, true);
        TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), manager);
        for (int i = 0; i < topDocs.scoreDocs.Length; i++)
        {
            long expectedSeqNo = seqNos[i];
            FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[i]);
            AssertEquals(expectedSeqNo, ((long)(fieldDoc.fields[0])).IntValue());
        }

        reader.Dispose();
        dir.Dispose();
    }

    // Test that sort on sorted numeric field without sort optimization and
    // with sort optimization produce the same results
    public virtual void TestSortOptimizationOnSortedNumericField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(5000);
        for (int i = 0; i < numDocs; ++i)
        {
            int value = Random().NextInt();
            int value2 = Random().NextInt();
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new LongField("my_field", value, Field.Store.NO));
            doc.Add(new LongField("my_field", value2, Field.Store.NO));
            writer.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        // single threaded so totalHits is deterministic
        IndexSearcher searcher = NewSearcher(reader, true, true, false);
        SortedNumericSelector.Type type = RandomPicks.RandomFrom(Random(), SortedNumericSelector.Type.Values());
        bool reverse = Random().NextBoolean();
        SortField sortField = LongField.NewSortField("my_field", reverse, type);
        sortField.SetOptimizeSortWithIndexedData(false);
        // sort without sort optimization
        Sort sort = new Sort(sortField);
        SortField sortField2 = LongField.NewSortField("my_field", reverse, type);
        // sort with sort optimization
        Sort sort2 = new Sort(sortField2);
        Query query = new MatchAllDocsQuery();
        int totalHitsThreshold = 3;
        long expectedCollectedHits = 0;
        long collectedHits = 0;
        long collectedHits2 = 0;
        int visitedHits = 0;
        ScoreDoc after = null;
        while (visitedHits < numDocs)
        {
            int batch = 1 + Random().NextInt(100);
            int expectedHits = Math.Min(numDocs - visitedHits, batch);
            CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(sort, batch, (FieldDoc)(after), totalHitsThreshold, true);
            TopDocs topDocs = searcher.Search(query, manager);
            ScoreDoc[] scoreDocs = topDocs.scoreDocs;
            CollectorManager<TopFieldCollector, TopFieldDocs> manager2 = new TopFieldCollectorManager(sort2, batch, (FieldDoc)(after), totalHitsThreshold, true);
            TopDocs topDocs2 = searcher.Search(query, manager2);
            ScoreDoc[] scoreDocs2 = topDocs2.scoreDocs;
            // assert that the resulting hits are the same
            AssertEquals(expectedHits, topDocs.scoreDocs.Length);
            AssertEquals(topDocs.scoreDocs.Length, topDocs2.scoreDocs.Length);
            for (int i = 0; i < scoreDocs.Length; i++)
            {
                FieldDoc fieldDoc = (FieldDoc)(scoreDocs[i]);
                FieldDoc fieldDoc2 = (FieldDoc)(scoreDocs2[i]);
                AssertEquals(fieldDoc.fields[0], fieldDoc2.fields[0]);
                AssertEquals(fieldDoc.doc, fieldDoc2.doc);
                visitedHits++;
            }

            expectedCollectedHits += numDocs;
            collectedHits += topDocs.totalHits.Value();
            collectedHits2 += topDocs2.totalHits.Value();
            after = scoreDocs[expectedHits - 1];
        }

        AssertEquals(visitedHits, numDocs);
        AssertEquals(expectedCollectedHits, collectedHits);
        // assert that the second sort with optimization collected less or equal hits
        AssertTrue(collectedHits >= collectedHits2);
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

    public virtual void TestStringSortOptimization()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig());
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            BytesRef value = new BytesRef(Convert.ToString(Random().NextInt(1000)));
            doc.Add(new KeywordField("my_field", value, Field.Store.NO));
            writer.AddDocument(doc);
            // multiple segments
            if (i % 2000 == 0)
                writer.Flush();
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        DoTestStringSortOptimization(reader);
        DoTestStringSortOptimizationDisabled(reader);
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestStringSortOptimizationWithMissingValues()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        int numDocs = AtLeast(10000);
        // one segment with all values missing to start with
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        for (int i = 0; i < numDocs - 2; ++i)
        {
            // multiple segments
            if (i % 2000 == 0)
                writer.Flush();
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            if (Random().NextInt(2) == 0)
            {
                BytesRef value = new BytesRef(Convert.ToString(Random().NextInt(1000)));
                doc.Add(new KeywordField("my_field", value, Field.Store.NO));
            }

            writer.AddDocument(doc);
        }

        writer.Flush();
        // And one empty segment with all values missing to finish with
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        DoTestStringSortOptimization(reader);
        reader.Dispose();
        dir.Dispose();
    }

    private void DoTestStringSortOptimization(Org.Apache.Lucene.Index.DirectoryReader reader)
    {
        int numDocs = reader.NumDocs();
        int numHits = 5;
        {
            // simple ascending sort
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN);
            sortField.SetMissingValue(SortField.STRING_LAST);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSort(reader, sort, numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // simple descending sort
            SortField sortField = KeywordField.NewSortField("my_field", true, SortedSetSelector.Type.MIN);
            sortField.SetMissingValue(SortField.STRING_FIRST);
            Sort sort = new Sort(sortField);
            TopDocs topDocs = AssertSort(reader, sort, numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // ascending sort that returns missing values first
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN);
            sortField.SetMissingValue(SortField.STRING_FIRST);
            Sort sort = new Sort(sortField);
            AssertSort(reader, sort, numHits, null);
        }

        {
            // descending sort that returns missing values last
            SortField sortField = KeywordField.NewSortField("my_field", true, SortedSetSelector.Type.MIN);
            sortField.SetMissingValue(SortField.STRING_LAST);
            Sort sort = new Sort(sortField);
            AssertSort(reader, sort, numHits, null);
        }

        {
            // paging ascending sort with after
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN);
            sortField.SetMissingValue(SortField.STRING_LAST);
            Sort sort = new Sort(sortField);
            BytesRef afterValue = new BytesRef(Random().NextBoolean() ? "23" : "230000000");
            FieldDoc after = new FieldDoc(2, Float.NaN, new object[] { afterValue });
            TopDocs topDocs = AssertSort(reader, sort, numHits, after);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // paging descending sort with after
            SortField sortField = KeywordField.NewSortField("my_field", true, SortedSetSelector.Type.MIN);
            sortField.SetMissingValue(SortField.STRING_FIRST);
            Sort sort = new Sort(sortField);
            BytesRef afterValue = new BytesRef(Random().NextBoolean() ? "17" : "170000000");
            FieldDoc after = new FieldDoc(2, Float.NaN, new object[] { afterValue });
            TopDocs topDocs = AssertSort(reader, sort, numHits, after);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // paging ascending sort with after that returns missing values first
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN);
            sortField.SetMissingValue(SortField.STRING_FIRST);
            Sort sort = new Sort(sortField);
            BytesRef afterValue = new BytesRef(Random().NextBoolean() ? "23" : "230000000");
            FieldDoc after = new FieldDoc(2, Float.NaN, new object[] { afterValue });
            TopDocs topDocs = AssertSort(reader, sort, numHits, after);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // paging descending sort with after that returns missing values first
            SortField sortField = KeywordField.NewSortField("my_field", true, SortedSetSelector.Type.MIN);
            sortField.SetMissingValue(SortField.STRING_LAST);
            Sort sort = new Sort(sortField);
            BytesRef afterValue = new BytesRef(Random().NextBoolean() ? "17" : "170000000");
            FieldDoc after = new FieldDoc(2, Float.NaN, new object[] { afterValue });
            TopDocs topDocs = AssertSort(reader, sort, numHits, after);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // test that if there is the secondary sort on _score, hits are still skipped
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN);
            sortField.SetMissingValue(SortField.STRING_LAST);
            Sort sort = new Sort(sortField, FIELD_SCORE);
            TopDocs topDocs = AssertSort(reader, sort, numHits, null);
            AssertNonCompetitiveHitsAreSkipped(topDocs.totalHits.Value(), numDocs);
        }

        {
            // test that if string field is a secondary sort, no optimization is run
            SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN);
            sortField.SetMissingValue(SortField.STRING_LAST);
            Sort sort = new Sort(FIELD_SCORE, sortField);
            TopDocs topDocs = AssertSort(reader, sort, numHits, null);
            AssertEquals(topDocs.totalHits.Value(), numDocs); // assert that all documents were collected => optimization was not run
        }
    }

    public virtual void DoTestStringSortOptimizationDisabled(Org.Apache.Lucene.Index.DirectoryReader reader)
    {
        SortField sortField = KeywordField.NewSortField("my_field", false, SortedSetSelector.Type.MIN);
        sortField.SetMissingValue(SortField.STRING_LAST);
        sortField.SetOptimizeSortWithIndexedData(false);
        Sort sort = new Sort(sortField);
        int numDocs = reader.NumDocs();
        int numHits = 5;
        int totalHitsThreshold = 5;
        CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(sort, numHits, null, totalHitsThreshold, true);
        IndexSearcher searcher = NewSearcher(reader, Random().NextBoolean(), Random().NextBoolean(), false);
        TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), manager);
        AssertEquals(numDocs, topDocs.totalHits.Value());
    }

    private TopDocs AssertSort(Org.Apache.Lucene.Index.DirectoryReader reader, Sort sort, int n, FieldDoc after)
    {
        TopDocs topDocs = AssertSearchHits(reader, sort, n, after);
        SortField[] sortField2 = ArrayUtil.GrowExact(sort.GetSort(), sort.GetSort().Length + 1);
        // A secondary sort on reverse doc ID is the best way to catch bugs if the comparator filters
        // too aggressively
        sortField2[sortField2.Length - 1] = new SortField(null, Type.DOC, true);
        FieldDoc after2 = null;
        if (after != null)
        {
            object[] afterFields2 = ArrayUtil.GrowExact(after.fields, after.fields.Length + 1);
            afterFields2[afterFields2.Length - 1] = int.MaxValue;
            after2 = new FieldDoc(after.doc, after.score, afterFields2);
        }

        AssertSearchHits(reader, new Sort(sortField2), n, after2);
        return topDocs;
    }

    private TopDocs AssertSearchHits(Org.Apache.Lucene.Index.DirectoryReader reader, Sort sort, int n, FieldDoc after)
    {
        // single threaded so totalHits is deterministic
        IndexSearcher searcher = NewSearcher(reader, true, true, false);
        Query query = new MatchAllDocsQuery();
        CollectorManager<TopFieldCollector, TopFieldDocs> manager = new TopFieldCollectorManager(sort, n, after, n, true);
        TopDocs topDocs = searcher.Search(query, manager);
        IndexSearcher unoptimizedSearcher = NewSearcher(new NoIndexDirectoryReader(reader), true, true, false);
        TopDocs unoptimizedTopDocs = unoptimizedSearcher.Search(query, manager);
        CheckHits.CheckEqual(query, unoptimizedTopDocs.scoreDocs, topDocs.scoreDocs);
        return topDocs;
    }

    private sealed class NoIndexDirectoryReader : FilterDirectoryReader
    {
        public NoIndexDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in) : base(@in, new AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper())
        {
        }

        private sealed class AnonymousOrgApacheLuceneIndexFilterDirectoryReaderSubReaderWrapper : Org.Apache.Lucene.Index.FilterDirectoryReader.SubReaderWrapper
        {
            public override LeafReader Wrap(LeafReader reader)
            {
                return new NoIndexLeafReader(reader);
            }
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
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
