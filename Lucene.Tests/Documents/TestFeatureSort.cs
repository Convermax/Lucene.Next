using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Documents;

public class TestFeatureSort : LuceneTestCase
{
    public virtual void TestFeature()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig();
        config.MergePolicy = NewLogMergePolicy();
        config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Document doc = new Document();
        doc.Add(new FeatureField("field", "name", 30.1F));
        doc.Add(NewStringField("value", "30.1", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FeatureField("field", "name", 1.3F));
        doc.Add(NewStringField("value", "1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FeatureField("field", "name", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        StoredFields storedFields = searcher.GetStoredFields();
        Sort sort = new Sort(FeatureField.NewFeatureSort("field", "name"));
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // numeric order
        AssertEquals("30.1", storedFields.GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("4.2", storedFields.GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertEquals("1.3", storedFields.GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMissing()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig();
        config.MergePolicy = NewLogMergePolicy();
        config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Document doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FeatureField("field", "name", 1.3F));
        doc.Add(NewStringField("value", "1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FeatureField("field", "name", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(FeatureField.NewFeatureSort("field", "name"));
        StoredFields storedFields = searcher.GetStoredFields();
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null is treated as 0
        AssertEquals("4.2", storedFields.GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("1.3", storedFields.GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertNull(storedFields.GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMissingFieldInSegment()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig();
        config.MergePolicy = NewLogMergePolicy();
        config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Document doc = new Document();
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Document();
        doc.Add(new FeatureField("field", "name", 1.3F));
        doc.Add(NewStringField("value", "1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FeatureField("field", "name", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(FeatureField.NewFeatureSort("field", "name"));
        StoredFields storedFields = searcher.GetStoredFields();
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null is treated as 0
        AssertEquals("4.2", storedFields.GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("1.3", storedFields.GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertNull(storedFields.GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMissingFeatureNameInSegment()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig();
        config.MergePolicy = NewLogMergePolicy();
        config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Document doc = new Document();
        doc.Add(new FeatureField("field", "different_name", 0.5F));
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Document();
        doc.Add(new FeatureField("field", "name", 1.3F));
        doc.Add(NewStringField("value", "1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FeatureField("field", "name", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(FeatureField.NewFeatureSort("field", "name"));
        StoredFields storedFields = searcher.GetStoredFields();
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(3, td.TotalHits.Value);
        // null is treated as 0
        AssertEquals("4.2", storedFields.GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("1.3", storedFields.GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertNull(storedFields.GetDocument(td.ScoreDocs[2].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestFeatureMultipleMissing()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig();
        config.MergePolicy = NewLogMergePolicy();
        config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, config);
        Document doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FeatureField("field", "name", 1.3F));
        doc.Add(NewStringField("value", "1.3", Field.Store.Yes));
        writer.AddDocument(doc);
        doc = new Document();
        doc.Add(new FeatureField("field", "name", 4.2F));
        doc.Add(NewStringField("value", "4.2", Field.Store.Yes));
        writer.AddDocument(doc);
        IndexReader ir = writer.GetReader();
        writer.Dispose();
        IndexSearcher searcher = NewSearcher(ir);
        Sort sort = new Sort(FeatureField.NewFeatureSort("field", "name"));
        StoredFields storedFields = searcher.GetStoredFields();
        TopDocs td = searcher.Search(MatchAllDocsQuery.Instance, 10, sort);
        AssertEquals(7, td.TotalHits.Value);
        // null is treated as 0
        AssertEquals("4.2", storedFields.GetDocument(td.ScoreDocs[0].Doc)["value"]);
        AssertEquals("1.3", storedFields.GetDocument(td.ScoreDocs[1].Doc)["value"]);
        AssertNull(storedFields.GetDocument(td.ScoreDocs[2].Doc)["value"]);
        AssertNull(storedFields.GetDocument(td.ScoreDocs[3].Doc)["value"]);
        AssertNull(storedFields.GetDocument(td.ScoreDocs[4].Doc)["value"]);
        AssertNull(storedFields.GetDocument(td.ScoreDocs[5].Doc)["value"]);
        AssertNull(storedFields.GetDocument(td.ScoreDocs[6].Doc)["value"]);
        ir.Dispose();
        dir.Dispose();
    }

    // This duel gives compareBottom and compareTop some coverage
    public virtual void TestDuelFloat()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int d = 0; d < numDocs; ++d)
        {
            Document doc = new Document();
            if (Random().NextBoolean())
            {
                float f;
                do
                {
                    int freq = TestUtil.NextInt(Random(), 1, FeatureField.MaxFreq);
                    f = FeatureField.DecodeFeatureValue(freq);
                }
                while (f < FloatUtils.MinNormal);
                doc.Add(new NumericDocValuesField("float", FloatUtils.FloatToIntBits(f)));
                doc.Add(new FeatureField("feature", "foo", f));
            }

            w.AddDocument(doc);
        }

        IndexReader r = w.GetReader();
        w.Dispose();
        IndexSearcher searcher = NewSearcher(r);
        TopDocs topDocs = null;
        TopDocs featureTopDocs = null;
        do
        {
            if (topDocs == null)
            {
                topDocs = searcher.Search(MatchAllDocsQuery.Instance, 10, new Sort(new SortField("float", SortFieldType.Float, true)));
                featureTopDocs = searcher.Search(MatchAllDocsQuery.Instance, 10, new Sort(FeatureField.NewFeatureSort("feature", "foo")));
            }
            else
            {
                topDocs = searcher.SearchAfter(topDocs.ScoreDocs[topDocs.ScoreDocs.Length - 1], MatchAllDocsQuery.Instance, 10, new Sort(new SortField("float", SortFieldType.Float, true)));
                featureTopDocs = searcher.SearchAfter(featureTopDocs.ScoreDocs[featureTopDocs.ScoreDocs.Length - 1], MatchAllDocsQuery.Instance, 10, new Sort(FeatureField.NewFeatureSort("feature", "foo")));
            }

            CheckHits.CheckEqual(MatchAllDocsQuery.Instance, topDocs.ScoreDocs, featureTopDocs.ScoreDocs);
        }
        while (topDocs.ScoreDocs.Length > 0);
        r.Dispose();
        dir.Dispose();
    }
}
