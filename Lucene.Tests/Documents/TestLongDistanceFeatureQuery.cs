using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Documents;

public class TestLongDistanceFeatureQuery : LuceneTestCase
{
    public virtual void TestEqualsAndHashcode()
    {
        Query q1 = LongField.NewDistanceFeatureQuery("foo", 3, 10, 5);
        Query q2 = LongField.NewDistanceFeatureQuery("foo", 3, 10, 5);
        QueryUtils.CheckEqual(q1, q2);
        Query q3 = LongField.NewDistanceFeatureQuery("bar", 3, 10, 5);
        QueryUtils.CheckUnequal(q1, q3);
        Query q4 = LongField.NewDistanceFeatureQuery("foo", 4, 10, 5);
        QueryUtils.CheckUnequal(q1, q4);
        Query q5 = LongField.NewDistanceFeatureQuery("foo", 3, 9, 5);
        QueryUtils.CheckUnequal(q1, q5);
        Query q6 = LongField.NewDistanceFeatureQuery("foo", 3, 10, 6);
        QueryUtils.CheckUnequal(q1, q6);
    }

    public virtual void TestBasics()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        Document doc = new Document();
        LongField field = new LongField("foo", 0L, Field.Store.No);
        doc.Add(field);
        field.SetLongValue(3);
        w.AddDocument(doc);
        field.SetLongValue(12);
        w.AddDocument(doc);
        field.SetLongValue(8);
        w.AddDocument(doc);
        field.SetLongValue(-1);
        w.AddDocument(doc);
        field.SetLongValue(7);
        w.AddDocument(doc);
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LongField.NewDistanceFeatureQuery("foo", 3, 10, 5);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(2, 1);
        TopDocs topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.ScoreDocs.Length);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(1, (float)(3F * (5.0 / (5.0 + 2.0)))), new ScoreDoc(2, (float)(3F * (5.0 / (5.0 + 2.0)))) }, topHits.ScoreDocs);
        q = LongField.NewDistanceFeatureQuery("foo", 3, 7, 5);
        collectorManager = new TopScoreDocCollectorManager(2, 1);
        topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.ScoreDocs.Length);
        CheckHits.CheckExplanations(q, "", searcher);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(4, (float)(3F * (5.0 / (5.0 + 0.0)))), new ScoreDoc(2, (float)(3F * (5.0 / (5.0 + 1.0)))) }, topHits.ScoreDocs);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestOverUnderFlow()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        Document doc = new Document();
        LongField field = new LongField("foo", 0L, Field.Store.No);
        doc.Add(field);
        field.SetLongValue(3);
        w.AddDocument(doc);
        field.SetLongValue(12);
        w.AddDocument(doc);
        field.SetLongValue(-10);
        w.AddDocument(doc);
        field.SetLongValue(long.MaxValue);
        w.AddDocument(doc);
        field.SetLongValue(long.MinValue);
        w.AddDocument(doc);
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LongField.NewDistanceFeatureQuery("foo", 3, long.MaxValue - 1, 100);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(2, 1);
        TopDocs topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.ScoreDocs.Length);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(3, (float)(3F * (100.0 / (100.0 + 1.0)))), new ScoreDoc(0, (float)(3F * (100.0 / (100.0 + long.MaxValue)))) }, topHits.ScoreDocs);
        q = LongField.NewDistanceFeatureQuery("foo", 3, long.MinValue + 1, 100);
        topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.ScoreDocs.Length);
        CheckHits.CheckExplanations(q, "", searcher);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(4, (float)(3F * (100.0 / (100.0 + 1.0)))), new ScoreDoc(0, (float)(3F * (100.0 / (100.0 + long.MaxValue)))) }, topHits.ScoreDocs);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingField()
    {
        IndexReader reader = new MultiReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LongField.NewDistanceFeatureQuery("foo", 3, 10, 5);
        TopDocs topHits = searcher.Search(q, 2);
        AssertEquals(0, topHits.TotalHits.Value);
    }

    public virtual void TestMissingValue()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        Document doc = new Document();
        LongField field = new LongField("foo", 0L, Field.Store.No);
        doc.Add(field);
        field.SetLongValue(3);
        w.AddDocument(doc);
        w.AddDocument(new Document());
        field.SetLongValue(7);
        w.AddDocument(doc);
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LongField.NewDistanceFeatureQuery("foo", 3, 10, 5);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(3, 1);
        TopDocs topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.ScoreDocs.Length);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(2, (float)(3F * (5.0 / (5.0 + 3.0)))), new ScoreDoc(0, (float)(3F * (5.0 / (5.0 + 7.0)))) }, topHits.ScoreDocs);
        CheckHits.CheckExplanations(q, "", searcher);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiValued()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        w.w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        Document doc = new Document();
        foreach (long v in new long[]
        {
            3,
            1000,
            long.MaxValue
        }

        )
        {
            doc.Add(new LongField("foo", v, Field.Store.No));
        }

        w.AddDocument(doc);
        doc = new Document();
        foreach (long v in new long[]
        {
            -100,
            12,
            999
        }

        )
        {
            doc.Add(new LongField("foo", v, Field.Store.No));
        }

        w.AddDocument(doc);
        doc = new Document();
        foreach (long v in new long[]
        {
            long.MinValue,
            -1000,
            8
        }

        )
        {
            doc.Add(new LongField("foo", v, Field.Store.No));
        }

        w.AddDocument(doc);
        doc = new Document();
        foreach (long v in new long[]
        {
            -1
        }

        )
        {
            doc.Add(new LongField("foo", v, Field.Store.No));
        }

        w.AddDocument(doc);
        doc = new Document();
        foreach (long v in new long[]
        {
            long.MinValue,
            7
        }

        )
        {
            doc.Add(new LongField("foo", v, Field.Store.No));
        }

        w.AddDocument(doc);
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LongField.NewDistanceFeatureQuery("foo", 3, 10, 5);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(2, 1);
        TopDocs topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.ScoreDocs.Length);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(1, (float)(3F * (5.0 / (5.0 + 2.0)))), new ScoreDoc(2, (float)(3F * (5.0 / (5.0 + 2.0)))) }, topHits.ScoreDocs);
        q = LongField.NewDistanceFeatureQuery("foo", 3, 7, 5);
        collectorManager = new TopScoreDocCollectorManager(2, 1);
        topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.ScoreDocs.Length);
        CheckHits.CheckExplanations(q, "", searcher);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(4, (float)(3F * (5.0 / (5.0 + 0.0)))), new ScoreDoc(2, (float)(3F * (5.0 / (5.0 + 1.0)))) }, topHits.ScoreDocs);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        IndexWriter w = new IndexWriter(dir, iwc);
        w.Config.Codec.CompoundFormat.ShouldUseCompoundFile = Random().NextBoolean();
        Document doc = new Document();
        LongField field = new LongField("foo", 0L, Field.Store.No);
        doc.Add(field);
        int numDocs = AtLeast(10000);
        for (int i = 0; i < numDocs; ++i)
        {
            long v = Random().NextLong();
            field.SetLongValue(v);
            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        IndexSearcher searcher = NewSearcher(reader);
        for (int iter = 0; iter < 10; ++iter)
        {
            long origin = Random().NextLong();
            long pivotDistance;
            do
            {
                pivotDistance = Random().NextLong();
            }
            while (pivotDistance <= 0);
            float boost = (1 + Random().NextInt(10)) / 3F;
            Query q = LongField.NewDistanceFeatureQuery("foo", boost, origin, pivotDistance);
            CheckHits.CheckTopScores(Random(), q, searcher);
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}
