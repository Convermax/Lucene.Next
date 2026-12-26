using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestIndexOrDocValuesQuery : LuceneTestCase
{
    public virtual void TestUseIndexForSelectiveQueries()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = TestUtil.GetDefaultCodec();
        IndexWriter w = new IndexWriter(dir, iwc);
        for (int i = 0; i < 2000; ++i)
        {
            Document doc = new Document();
            if (i == 42)
            {
                doc.Add(new StringField("f1", "bar", Field.Store.No));
                doc.Add(new LongPoint("f2", 42L));
                doc.Add(new NumericDocValuesField("f2", 42L));
            }
            else if (i == 100)
            {
                doc.Add(new StringField("f1", "foo", Field.Store.No));
                doc.Add(new LongPoint("f2", 2L));
                doc.Add(new NumericDocValuesField("f2", 2L));
            }
            else
            {
                doc.Add(new StringField("f1", "bar", Field.Store.No));
                doc.Add(new LongPoint("f2", 2L));
                doc.Add(new NumericDocValuesField("f2", 2L));
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(w);
        IndexSearcher searcher = NewSearcher(reader);
        searcher.QueryCache = null;
        // The term query is more selective, so the IndexOrDocValuesQuery should use doc values
        Query q1 = new BooleanQuery.Builder().Add(new TermQuery(new Term("f1", "foo")), Occur.Must).Add(new IndexOrDocValuesQuery(LongPoint.NewExactQuery("f2", 2), NumericDocValuesField.NewSlowRangeQuery("f2", 2L, 2L)), Occur.Must).Build();
        QueryUtils.Check(Random(), q1, searcher);
        Weight w1 = searcher.CreateWeight(searcher.Rewrite(q1), ScoreMode.Complete, 1);
        Scorer s1 = w1.GetScorer(searcher.IndexReader.Leaves[0]);
        // means we use doc values
        AssertNotNull(s1.GetTwoPhaseIterator());
        // The term query is less selective, so the IndexOrDocValuesQuery should use points
        Query q2 = new BooleanQuery.Builder().Add(new TermQuery(new Term("f1", "bar")), Occur.Must).Add(new IndexOrDocValuesQuery(LongPoint.NewExactQuery("f2", 42), NumericDocValuesField.NewSlowRangeQuery("f2", 42L, 42L)), Occur.Must).Build();
        QueryUtils.Check(Random(), q2, searcher);
        Weight w2 = searcher.CreateWeight(searcher.Rewrite(q2), ScoreMode.Complete, 1);
        Scorer s2 = w2.GetScorer(searcher.IndexReader.Leaves[0]);
        // means we use points
        AssertNull(s2.GetTwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestUseIndexForSelectiveMultiValueQueries()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = TestUtil.GetDefaultCodec();
        IndexWriter w = new IndexWriter(dir, iwc);
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            if (i < numDocs / 2)
            {
                doc.Add(new StringField("f1", "bar", Field.Store.No));
                for (int j = 0; j < 500; j++)
                {
                    doc.Add(new LongField("f2", 42L, Field.Store.No));
                }
            }
            else if (i == numDocs / 2)
            {
                doc.Add(new StringField("f1", "foo", Field.Store.No));
                doc.Add(new LongField("f2", 2L, Field.Store.No));
            }
            else
            {
                doc.Add(new StringField("f1", "bar", Field.Store.No));
                for (int j = 0; j < 100; j++)
                {
                    doc.Add(new LongField("f2", 2L, Field.Store.No));
                }
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(w);
        IndexSearcher searcher = NewSearcher(reader);
        searcher.QueryCache = null;
        // The term query is less selective, so the IndexOrDocValuesQuery should use points
        Query q1 = new BooleanQuery.Builder().Add(new TermQuery(new Term("f1", "bar")), Occur.Must).Add(new IndexOrDocValuesQuery(LongPoint.NewExactQuery("f2", 2), SortedNumericDocValuesField.NewSlowRangeQuery("f2", 2L, 2L)), Occur.Must).Build();
        QueryUtils.Check(Random(), q1, searcher);
        Weight w1 = searcher.CreateWeight(searcher.Rewrite(q1), ScoreMode.Complete, 1);
        Scorer s1 = w1.GetScorer(searcher.IndexReader.Leaves[0]);
        // means we use points
        AssertNull(s1.GetTwoPhaseIterator());
        // The term query is less selective, so the IndexOrDocValuesQuery should use points
        Query q2 = new BooleanQuery.Builder().Add(new TermQuery(new Term("f1", "bar")), Occur.Must).Add(new IndexOrDocValuesQuery(LongPoint.NewExactQuery("f2", 42), SortedNumericDocValuesField.NewSlowRangeQuery("f2", 42, 42L)), Occur.Must).Build();
        QueryUtils.Check(Random(), q2, searcher);
        Weight w2 = searcher.CreateWeight(searcher.Rewrite(q2), ScoreMode.Complete, 1);
        Scorer s2 = w2.GetScorer(searcher.IndexReader.Leaves[0]);
        // means we use points
        AssertNull(s2.GetTwoPhaseIterator());
        // The term query is more selective, so the IndexOrDocValuesQuery should use doc values
        Query q3 = new BooleanQuery.Builder().Add(new TermQuery(new Term("f1", "foo")), Occur.Must).Add(new IndexOrDocValuesQuery(LongPoint.NewExactQuery("f2", 42), SortedNumericDocValuesField.NewSlowRangeQuery("f2", 42, 42L)), Occur.Must).Build();
        QueryUtils.Check(Random(), q3, searcher);
        Weight w3 = searcher.CreateWeight(searcher.Rewrite(q3), ScoreMode.Complete, 1);
        Scorer s3 = w3.GetScorer(searcher.IndexReader.Leaves[0]);
        // means we use doc values
        AssertNotNull(s3.GetTwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // Weight#count is delegated to the inner weight
    public virtual void TestQueryMatchesCount()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = TestUtil.GetDefaultCodec();
        IndexWriter w = new IndexWriter(dir, iwc);
        int numDocs = Random().NextInt(5000);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            doc.Add(new LongPoint("f2", 42L));
            doc.Add(new SortedNumericDocValuesField("f2", 42L));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader reader = DirectoryReader.Open(w);
        IndexSearcher searcher = NewSearcher(reader);
        IndexOrDocValuesQuery query = new IndexOrDocValuesQuery(LongPoint.NewExactQuery("f2", 42), SortedNumericDocValuesField.NewSlowRangeQuery("f2", 42, 42L));
        QueryUtils.Check(Random(), query, searcher);
        int searchCount = searcher.Count(query);
        Weight weight = searcher.CreateWeight(query, ScoreMode.Complete, 1);
        int weightCount = 0;
        foreach (LeafReaderContext leafReaderContext in reader.Leaves)
        {
            weightCount += weight.Count(leafReaderContext);
        }

        AssertEquals(searchCount, weightCount);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestQueryMatchesAllOrNone()
    {
        var config = NewIndexWriterConfig();
        config.Codec = TestUtil.GetDefaultCodec();
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, config))
        {
            int numDocs = TestUtil.NextInt(Random(), 1, 100);
            for (int i = 0; i < numDocs; ++i)
            {
                Document doc = new Document();
                doc.Add(new LongPoint("f2", i));
                doc.Add(new SortedNumericDocValuesField("f2", i));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
            using (IndexReader reader = DirectoryReader.Open(w))
            {
                IndexSearcher searcher = NewSearcher(reader);
                // range with all docs
                IndexOrDocValuesQuery query = new IndexOrDocValuesQuery(LongPoint.NewRangeQuery("f2", 0, numDocs), SortedNumericDocValuesField.NewSlowRangeQuery("f2", 0, numDocs));
                QueryUtils.Check(Random(), query, searcher);
                AssertSame(typeof(MatchAllDocsQuery), query.Rewrite(searcher).GetType());
                // range with no docs
                query = new IndexOrDocValuesQuery(LongPoint.NewRangeQuery("f2", numDocs + 1, numDocs + 200), SortedNumericDocValuesField.NewSlowRangeQuery("f2", numDocs + 1, numDocs + 200));
                QueryUtils.Check(Random(), query, searcher);
                AssertSame(typeof(MatchNoDocsQuery), query.Rewrite(searcher).GetType());
            }
        }
    }

    public virtual void TestRewriteToFieldExistsWhenBothSidesCoverAllValues()
    {
        var config = NewIndexWriterConfig();
        config.Codec = TestUtil.GetDefaultCodec();
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, config))
        {
            for (int i = 0; i < 10; ++i)
            {
                Document doc = new Document();
                // sparse field: a value on every doc but one, so it can't rewrite to MatchAllDocsQuery
                if (i != 5)
                {
                    doc.Add(new LongPoint("sparse", 100 + i));
                    doc.Add(SortedNumericDocValuesField.IndexedField("sparse", 100 + i));
                }

                w.AddDocument(doc);
            }

            w.ForceMerge(1);

            using (IndexReader reader = DirectoryReader.Open(w))
            {
                IndexSearcher searcher = NewSearcher(reader);
                // A range covering every value of the sparse field: both the point and the doc-values side
                // rewrite to a FieldExistsQuery, so the wrapper collapses to a single FieldExistsQuery
                // rather than re-wrapping two identical queries.
                IndexOrDocValuesQuery query = new IndexOrDocValuesQuery(LongPoint.NewRangeQuery("sparse", 0, 250), SortedNumericDocValuesField.NewSlowRangeQuery("sparse", 0, 250));
                QueryUtils.Check(Random(), query, searcher);
                AssertEquals(new FieldExistsQuery("sparse"), query.Rewrite(searcher));
            }
        }
    }
}
