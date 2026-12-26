using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Util;

namespace Lucene.Search.Comparators;

public class TestNumericComparator : LuceneTestCase
{
    public virtual void TestEmptyCompetitiveIteratorOptimization()
    {
        int numDocs = AtLeast(1000);
        using (var dir = NewDirectory())
        {
            using (var writer = new IndexWriter(dir, new IndexWriterConfig() { MergePolicy = NewLogMergePolicy() }))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    var doc = new Document();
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
                    AssertEquals(1, reader.Leaves.Count);
                    var leafContext = reader.Leaves[0];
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
            using (var writer = new IndexWriter(dir, new IndexWriterConfig() { MergePolicy = NewLogMergePolicy() }))
            {
                // index docs without missing values:
                for (int i = 0; i < numDocs; i++)
                {
                    var doc = new Document();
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
                var missingDoc = new Document();
                missingDoc.Add(new NumericDocValuesField("another_field", numDocs));
                writer.AddDocument(missingDoc);
                writer.Flush();
                using (var reader = DirectoryReader.Open(writer))
                {
                    var indexSearcher = NewSearcher(reader);
                    indexSearcher.QueryCache = null;
                    {
                        var sortField = new SortField("long_field_1", SortFieldType.Long, false, long.MinValue);
                        var topDocs = indexSearcher.Search(MatchAllDocsQuery.Instance, 3, new Sort(sortField));
                        AssertEquals(numDocs, topDocs.ScoreDocs[0].Doc);
                        AssertEquals(long.MinValue, ((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
                        AssertEquals(0, topDocs.ScoreDocs[1].Doc);
                        AssertEquals(0L, ((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));
                        AssertEquals(1, topDocs.ScoreDocs[2].Doc);
                        AssertEquals(1L, ((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0));
                    }

                    {
                        var sortField = new SortField("long_field_2", SortFieldType.Long, false, long.MinValue);
                        var topDocs = indexSearcher.Search(MatchAllDocsQuery.Instance, 3, new Sort(sortField));
                        AssertEquals(numDocs, topDocs.ScoreDocs[0].Doc);
                        AssertEquals(long.MinValue, ((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
                        AssertEquals(0, topDocs.ScoreDocs[1].Doc);
                        AssertEquals(0L, ((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));
                        AssertEquals(1, topDocs.ScoreDocs[2].Doc);
                        AssertEquals(1L, ((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0));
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
            using (var writer = new IndexWriter(dir, new IndexWriterConfig() { MergePolicy = NewLogMergePolicy() }))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    var doc = new Document();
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
                    indexSearcher.QueryCache = null;
                    foreach (string field in new string[]
                    {
                        "field_1",
                        "field_2"
                    }

                    )
                    {
                        var sortField = new SortField(field, SortFieldType.Long, false);
                        var topDocs = indexSearcher.Search(MatchAllDocsQuery.Instance, 3, new Sort(sortField));
                        AssertEquals(TotalHitsRelation.EqualTo, topDocs.TotalHits.Relation);
                        AssertEquals(numDocs, topDocs.TotalHits.Value);
                        AssertEquals(0, topDocs.ScoreDocs[0].Doc);
                        AssertEquals(0L, ((FieldDoc)topDocs.ScoreDocs[0]).Fields.GetValue(0));
                        AssertEquals(1, topDocs.ScoreDocs[1].Doc);
                        AssertEquals(1L, ((FieldDoc)topDocs.ScoreDocs[1]).Fields.GetValue(0));
                        AssertEquals(2, topDocs.ScoreDocs[2].Doc);
                        AssertEquals(2L, ((FieldDoc)topDocs.ScoreDocs[2]).Fields.GetValue(0));
                    }
                }
            }
        }
    }

    private static void AssertLongField(string fieldName, bool reverse, int bottom, LeafReaderContext leafContext)
    {
        var comparator1 = (LongComparator)new SortField(fieldName, SortFieldType.Long, reverse).GetComparator(1, Pruning.GreaterThanOrEqualTo);
        comparator1.queueFull = true;
        comparator1.hitsThresholdReached = true;
        comparator1.bottom = bottom;
        var leafComparator = comparator1.GetLeafComparator(leafContext);
        leafComparator.SetScorer(null);
        AssertEquals(DocIdSetIterator.NoMoreDocs, leafComparator.GetCompetitiveIterator().NextDoc());
    }

    private static void AssertIntField(string fieldName, bool reverse, int bottom, LeafReaderContext leafContext)
    {
        var comparator1 = (IntComparator)new SortField(fieldName, SortFieldType.Int, reverse).GetComparator(1, Pruning.GreaterThanOrEqualTo);
        comparator1.queueFull = true;
        comparator1.hitsThresholdReached = true;
        comparator1.bottom = bottom;
        var leafComparator = comparator1.GetLeafComparator(leafContext);
        leafComparator.SetScorer(null);
        AssertEquals(DocIdSetIterator.NoMoreDocs, leafComparator.GetCompetitiveIterator().NextDoc());
    }

    private static void AssertFloatField(string fieldName, bool reverse, int bottom, LeafReaderContext leafContext)
    {
        var comparator1 = (FloatComparator)new SortField(fieldName, SortFieldType.Float, reverse).GetComparator(1, Pruning.GreaterThanOrEqualTo);
        comparator1.queueFull = true;
        comparator1.hitsThresholdReached = true;
        comparator1.bottom = bottom;
        var leafComparator = comparator1.GetLeafComparator(leafContext);
        leafComparator.SetScorer(null);
        AssertEquals(DocIdSetIterator.NoMoreDocs, leafComparator.GetCompetitiveIterator().NextDoc());
    }

    private static void AssertDoubleField(string fieldName, bool reverse, int bottom, LeafReaderContext leafContext)
    {
        var comparator1 = (DoubleComparator)new SortField(fieldName, SortFieldType.Double, reverse).GetComparator(1, Pruning.GreaterThanOrEqualTo);
        comparator1.queueFull = true;
        comparator1.hitsThresholdReached = true;
        comparator1.bottom = bottom;
        var leafComparator = comparator1.GetLeafComparator(leafContext);
        leafComparator.SetScorer(null);
        AssertEquals(DocIdSetIterator.NoMoreDocs, leafComparator.GetCompetitiveIterator().NextDoc());
    }
}
