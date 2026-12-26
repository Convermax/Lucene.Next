using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Search;

public class TestFieldExistsQuery : LuceneTestCase
{
    public virtual void TestDocValuesRewriteWithTermsPresent()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            doc.Add(new DoubleDocValuesField("f", 2.0));
            doc.Add(new StringField("f", Random().NextBoolean() ? "yes" : "no", Field.Store.No));
            iw.AddDocument(doc);
        }

        iw.Commit();
        IndexReader reader = iw.GetReader();
        iw.Dispose();
        AssertThat(new FieldExistsQuery("f").Rewrite(NewSearcher(reader)), InstanceOf(typeof(MatchAllDocsQuery)));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocValuesRewriteWithPointValuesPresent()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            doc.Add(new BinaryPoint("dim", new byte[4], new byte[4]));
            doc.Add(new DoubleDocValuesField("dim", 2.0));
            iw.AddDocument(doc);
        }

        iw.Commit();
        IndexReader reader = iw.GetReader();
        iw.Dispose();
        AssertThat(new FieldExistsQuery("dim").Rewrite(NewSearcher(reader)), InstanceOf(typeof(MatchAllDocsQuery)));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocValuesRewriteWithDocValuesSkipperPresent()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            doc.Add(NumericDocValuesField.IndexedField("dim", 2));
            iw.AddDocument(doc);
        }

        iw.Commit();
        IndexReader reader = iw.GetReader();
        iw.Dispose();
        AssertEquals(MatchAllDocsQuery.Instance, new FieldExistsQuery("dim").Rewrite(NewSearcher(reader)));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocValuesNoRewrite()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            doc.Add(new DoubleDocValuesField("dim", 2.0));
            doc.Add(new BinaryPoint("dim", new byte[4], new byte[4]));
            iw.AddDocument(doc);
        }

        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            doc.Add(new DoubleDocValuesField("f", 2.0));
            doc.Add(new StringField("f", Random().NextBoolean() ? "yes" : "no", Field.Store.No));
            iw.AddDocument(doc);
        }

        iw.Commit();
        IndexReader reader = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        AssertThat(new FieldExistsQuery("dim").Rewrite(searcher), Not(InstanceOf(typeof(MatchAllDocsQuery))));
        AssertThat(new FieldExistsQuery("f").Rewrite(searcher), Not(InstanceOf(typeof(MatchAllDocsQuery))));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocValuesNoRewriteWithDocValues()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            Document doc = new Document();
            doc.Add(new NumericDocValuesField("dv1", 1));
            doc.Add(new SortedNumericDocValuesField("dv2", 1));
            doc.Add(new SortedNumericDocValuesField("dv2", 2));
            iw.AddDocument(doc);
        }

        iw.Commit();
        IndexReader reader = iw.GetReader();
        iw.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        AssertThat(new FieldExistsQuery("dv1").Rewrite(searcher), Not(InstanceOf(typeof(MatchAllDocsQuery))));
        AssertThat(new FieldExistsQuery("dv2").Rewrite(searcher), Not(InstanceOf(typeof(MatchAllDocsQuery))));
        AssertThat(new FieldExistsQuery("dv3").Rewrite(searcher), Not(InstanceOf(typeof(MatchAllDocsQuery))));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocValuesRandom()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Document doc = new Document();
                bool hasValue = Random().NextBoolean();
                if (hasValue)
                {
                    doc.Add(new NumericDocValuesField("dv1", 1));
                    doc.Add(new SortedNumericDocValuesField("dv2", 1));
                    doc.Add(new SortedNumericDocValuesField("dv2", 2));
                    doc.Add(new StringField("has_value", "yes", Field.Store.No));
                }

                doc.Add(new StringField("f", Random().NextBoolean() ? "yes" : "no", Field.Store.No));
                iw.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                iw.DeleteDocuments(new TermQuery(new Term("f", "no")));
            }

            iw.Commit();
            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            AssertSameMatches(searcher, new TermQuery(new Term("has_value", "yes")), new FieldExistsQuery("dv1"), false);
            AssertSameMatches(searcher, new TermQuery(new Term("has_value", "yes")), new FieldExistsQuery("dv2"), false);
            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestDocValuesApproximation()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Document doc = new Document();
                bool hasValue = Random().NextBoolean();
                if (hasValue)
                {
                    doc.Add(new NumericDocValuesField("dv1", 1));
                    doc.Add(new SortedNumericDocValuesField("dv2", 1));
                    doc.Add(new SortedNumericDocValuesField("dv2", 2));
                    doc.Add(new StringField("has_value", "yes", Field.Store.No));
                }

                doc.Add(new StringField("f", Random().NextBoolean() ? "yes" : "no", Field.Store.No));
                iw.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                iw.DeleteDocuments(new TermQuery(new Term("f", "no")));
            }

            iw.Commit();
            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            BooleanQuery.Builder @ref = new BooleanQuery.Builder();
            @ref.Add(new TermQuery(new Term("f", "yes")), Occur.Must);
            @ref.Add(new TermQuery(new Term("has_value", "yes")), Occur.Filter);
            BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
            bq1.Add(new TermQuery(new Term("f", "yes")), Occur.Must);
            bq1.Add(new FieldExistsQuery("dv1"), Occur.Filter);
            AssertSameMatches(searcher, @ref.Build(), bq1.Build(), true);
            BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
            bq2.Add(new TermQuery(new Term("f", "yes")), Occur.Must);
            bq2.Add(new FieldExistsQuery("dv2"), Occur.Filter);
            AssertSameMatches(searcher, @ref.Build(), bq2.Build(), true);
            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestDocValuesScore()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Document doc = new Document();
                bool hasValue = Random().NextBoolean();
                if (hasValue)
                {
                    doc.Add(new NumericDocValuesField("dv1", 1));
                    doc.Add(new SortedNumericDocValuesField("dv2", 1));
                    doc.Add(new SortedNumericDocValuesField("dv2", 2));
                    doc.Add(new StringField("has_value", "yes", Field.Store.No));
                }

                doc.Add(new StringField("f", Random().NextBoolean() ? "yes" : "no", Field.Store.No));
                iw.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                iw.DeleteDocuments(new TermQuery(new Term("f", "no")));
            }

            iw.Commit();
            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            float boost = Random().NextFloat() * 10;
            Query @ref = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("has_value", "yes"))), boost);
            Query q1 = new BoostQuery(new FieldExistsQuery("dv1"), boost);
            AssertSameMatches(searcher, @ref, q1, true);
            Query q2 = new BoostQuery(new FieldExistsQuery("dv2"), boost);
            AssertSameMatches(searcher, @ref, q2, true);
            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestDocValuesMissingField()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Document());
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        AssertEquals(0, searcher.Count(new FieldExistsQuery("f")));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocValuesAllDocsHaveField()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("f", 1));
        iw.AddDocument(doc);
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        AssertEquals(1, searcher.Count(new FieldExistsQuery("f")));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocValuesFieldExistsButNoDocsHaveField()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        // 1st segment has the field, but 2nd one does not
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("f", 1));
        iw.AddDocument(doc);
        iw.Commit();
        iw.AddDocument(new Document());
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        AssertEquals(1, searcher.Count(new FieldExistsQuery("f")));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDocValuesQueryMatchesCount()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int randomNumDocs = TestUtil.NextInt(Random(), 11, 100);
        int numMatchingDocs = 0;
        for (int i = 0; i < randomNumDocs; i++)
        {
            Document doc = new Document();
            // We select most documents randomly but keep two documents:
            //  * #0 ensures we will delete at least one document (with long between 0 and 9)
            //  * #10 ensures we will keep at least one document (with long greater than 9)
            if (i == 0 || i == 10 || Random().NextBoolean())
            {
                doc.Add(new LongPoint("long", i));
                doc.Add(new NumericDocValuesField("long", i));
                doc.Add(new StringField("string", "value", Field.Store.No));
                doc.Add(new SortedDocValuesField("string", new BytesRef("value")));
                numMatchingDocs++;
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        AssertSameCount(reader, searcher, "long", numMatchingDocs);
        AssertSameCount(reader, searcher, "string", numMatchingDocs);
        AssertSameCount(reader, searcher, "doesNotExist", 0);
        // Test that we can't count in O(1) when there are deleted documents
        w.w.Config.MergePolicy = NoMergePolicy.Instance;
        w.DeleteDocuments(LongPoint.NewRangeQuery("long", 0L, 9L));
        DirectoryReader reader2 = w.GetReader();
        IndexSearcher searcher2 = new IndexSearcher(reader2);
        Query testQuery = new FieldExistsQuery("long");
        Weight weight2 = searcher2.CreateWeight(testQuery, ScoreMode.Complete, 1);
        AssertEquals(-1, weight2.Count(reader2.Leaves[0]));
        IOUtils.Dispose(reader, reader2, w, dir);
    }

    public virtual void TestNormsRandom()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Document doc = new Document();
                bool hasValue = Random().NextBoolean();
                if (hasValue)
                {
                    doc.Add(new TextField("text1", "value", Field.Store.No));
                    doc.Add(new StringField("has_value", "yes", Field.Store.No));
                }

                doc.Add(new StringField("f", Random().NextBoolean() ? "yes" : "no", Field.Store.No));
                iw.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                iw.DeleteDocuments(new TermQuery(new Term("f", "no")));
            }

            iw.Commit();
            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            AssertSameMatches(searcher, new TermQuery(new Term("has_value", "yes")), new FieldExistsQuery("text1"), false);
            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestNormsApproximation()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Document doc = new Document();
                bool hasValue = Random().NextBoolean();
                if (hasValue)
                {
                    doc.Add(new TextField("text1", "value", Field.Store.No));
                    doc.Add(new StringField("has_value", "yes", Field.Store.No));
                }

                doc.Add(new StringField("f", Random().NextBoolean() ? "yes" : "no", Field.Store.No));
                iw.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                iw.DeleteDocuments(new TermQuery(new Term("f", "no")));
            }

            iw.Commit();
            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            BooleanQuery.Builder @ref = new BooleanQuery.Builder();
            @ref.Add(new TermQuery(new Term("f", "yes")), Occur.Must);
            @ref.Add(new TermQuery(new Term("has_value", "yes")), Occur.Filter);
            BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
            bq1.Add(new TermQuery(new Term("f", "yes")), Occur.Must);
            bq1.Add(new FieldExistsQuery("text1"), Occur.Filter);
            AssertSameMatches(searcher, @ref.Build(), bq1.Build(), true);
            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestNormsScore()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            Directory dir = NewDirectory();
            RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
            int numDocs = AtLeast(100);
            for (int i = 0; i < numDocs; ++i)
            {
                Document doc = new Document();
                bool hasValue = Random().NextBoolean();
                if (hasValue)
                {
                    doc.Add(new TextField("text1", "value", Field.Store.No));
                    doc.Add(new StringField("has_value", "yes", Field.Store.No));
                }

                doc.Add(new StringField("f", Random().NextBoolean() ? "yes" : "no", Field.Store.No));
                iw.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                iw.DeleteDocuments(new TermQuery(new Term("f", "no")));
            }

            iw.Commit();
            IndexReader reader = iw.GetReader();
            IndexSearcher searcher = NewSearcher(reader);
            iw.Dispose();
            float boost = Random().NextFloat() * 10;
            Query @ref = new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("has_value", "yes"))), boost);
            Query q1 = new BoostQuery(new FieldExistsQuery("text1"), boost);
            AssertSameMatches(searcher, @ref, q1, true);
            reader.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestNormsMissingField()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        iw.AddDocument(new Document());
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        AssertEquals(0, searcher.Count(new FieldExistsQuery("f")));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNormsAllDocsHaveField()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(new TextField("f", "value", Field.Store.No));
        iw.AddDocument(doc);
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        AssertEquals(1, searcher.Count(new FieldExistsQuery("f")));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNormsFieldExistsButNoDocsHaveField()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        // 1st segment has the field, but 2nd one does not
        Document doc = new Document();
        doc.Add(new TextField("f", "value", Field.Store.No));
        iw.AddDocument(doc);
        iw.Commit();
        iw.AddDocument(new Document());
        iw.Commit();
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        AssertEquals(1, searcher.Count(new FieldExistsQuery("f")));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNormsQueryMatchesCount()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int randomNumDocs = TestUtil.NextInt(Random(), 10, 100);
        FieldType noNormsFieldType = new FieldType();
        noNormsFieldType.OmitNorms = true;
        noNormsFieldType.IndexOptions = IndexOptions.Docs;
        Document doc = new Document();
        doc.Add(new TextField("text", "always here", Field.Store.No));
        doc.Add(new TextField("text_s", "", Field.Store.No));
        doc.Add(new Field("text_n", "always here", noNormsFieldType));
        w.AddDocument(doc);
        for (int i = 1; i < randomNumDocs; i++)
        {
            doc.Clear();
            doc.Add(new TextField("text", "some text", Field.Store.No));
            doc.Add(new TextField("text_s", "some text", Field.Store.No));
            doc.Add(new Field("text_n", "some here", noNormsFieldType));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        AssertNormsCountWithShortcut(searcher, "text", randomNumDocs);
        AssertNormsCountWithShortcut(searcher, "doesNotExist", 0);
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => searcher.Count(new FieldExistsQuery("text_n")));
        // docs that have a text field that analyzes to an empty token
        // stream still have a recorded norm value but don't show up in
        // Reader.getDocCount(field), so we can't use the shortcut for
        // these fields
        AssertNormsCountWithoutShortcut(searcher, "text_s", randomNumDocs);
        // We can still shortcut with deleted docs
        w.w.Config.MergePolicy = NoMergePolicy.Instance;
        // deletes all but the first doc
        w.DeleteDocuments(new Term("text", "text"));
        DirectoryReader reader2 = w.GetReader();
        IndexSearcher searcher2 = new IndexSearcher(reader2);
        AssertNormsCountWithShortcut(searcher2, "text", 1);
        IOUtils.Dispose(reader, reader2, w, dir);
    }

    private void AssertNormsCountWithoutShortcut(IndexSearcher searcher, string field, int expectedCount)
    {
        Query q = new FieldExistsQuery(field);
        Weight weight = searcher.CreateWeight(q, ScoreMode.Complete, 1);
        AssertEquals(-1, weight.Count(searcher.reader.Leaves[0]));
        AssertEquals(expectedCount, searcher.Count(q));
    }

    private void AssertNormsCountWithShortcut(IndexSearcher searcher, string field, int numMatchingDocs)
    {
        Query testQuery = new FieldExistsQuery(field);
        AssertEquals(numMatchingDocs, searcher.Count(testQuery));
        Weight weight = searcher.CreateWeight(testQuery, ScoreMode.Complete, 1);
        AssertEquals(numMatchingDocs, weight.Count(searcher.reader.Leaves[0]));
    }

    public virtual void TestKnnVectorRandom()
    {
        int iters = AtLeast(10);
        for (int iter = 0; iter < iters; ++iter)
        {
            using (Directory dir = NewDirectory())
            using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
            {
                int numDocs = AtLeast(100);
                for (int i = 0; i < numDocs; ++i)
                {
                    Document doc = new Document();
                    bool hasValue = Random().NextBoolean();
                    if (hasValue)
                    {
                        doc.Add(new KnnFloatVectorField("vector", RandomVector(5)));
                        doc.Add(new StringField("has_value", "yes", Field.Store.No));
                    }

                    doc.Add(new StringField("field", "value", Field.Store.No));
                    iw.AddDocument(doc);
                }

                if (Random().NextBoolean())
                {
                    iw.DeleteDocuments(new TermQuery(new Term("f", "no")));
                }

                iw.Commit();
                using (IndexReader reader = iw.GetReader())
                {
                    IndexSearcher searcher = NewSearcher(reader);
                    AssertSameMatches(searcher, new TermQuery(new Term("has_value", "yes")), new FieldExistsQuery("vector"), false);
                    float boost = Random().NextFloat() * 10;
                    AssertSameMatches(searcher, new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("has_value", "yes"))), boost), new BoostQuery(new FieldExistsQuery("vector"), boost), true);
                }
            }
        }
    }

    public virtual void TestKnnVectorMissingField()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            iw.AddDocument(new Document());
            iw.Commit();
            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                AssertEquals(0, searcher.Count(new FieldExistsQuery("f")));
            }
        }
    }

    public virtual void TestKnnVectorAllDocsHaveField()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            for (int i = 0; i < 100; ++i)
            {
                Document doc = new Document();
                doc.Add(new KnnFloatVectorField("vector", RandomVector(5)));
                iw.AddDocument(doc);
            }

            iw.Commit();
            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new FieldExistsQuery("vector");
                AssertThat(searcher.Rewrite(query), InstanceOf(typeof(MatchAllDocsQuery)));
                AssertEquals(100, searcher.Count(query));
            }
        }
    }

    public virtual void TestDeleteKnnVector()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            int numDocs = AtLeast(100);
            bool allDocsHaveVector = Random().NextBoolean();
            BitSet docWithVector = new FixedBitSet(numDocs);
            for (int i = 0; i < numDocs; ++i)
            {
                Document doc = new Document();
                if (allDocsHaveVector || Random().NextBoolean())
                {
                    doc.Add(new KnnFloatVectorField("vector", RandomVector(5)));
                    docWithVector.Set(i);
                }

                doc.Add(new StringField("id", Convert.ToString(i), Field.Store.No));
                iw.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                int numDeleted = Random().NextInt(numDocs) + 1;
                for (int i = 0; i < numDeleted; ++i)
                {
                    iw.DeleteDocuments(new Term("id", Convert.ToString(i)));
                    docWithVector.Clear(i);
                }
            }

            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                int count = searcher.Count(new FieldExistsQuery("vector"));
                AssertEquals(docWithVector.Cardinality(), count);
            }
        }
    }

    public virtual void TestKnnVectorConjunction()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            int numDocs = AtLeast(100);
            int numVectors = 0;
            bool allDocsHaveVector = Random().NextBoolean();
            for (int i = 0; i < numDocs; ++i)
            {
                Document doc = new Document();
                if (allDocsHaveVector || Random().NextBoolean())
                {
                    doc.Add(new KnnFloatVectorField("vector", RandomVector(5)));
                    numVectors++;
                }

                doc.Add(new StringField("field", "value" + (i % 2), Field.Store.No));
                iw.AddDocument(doc);
            }

            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                Occur occur = Random().NextBoolean() ? Occur.Must : Occur.Filter;
                BooleanQuery booleanQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("field", "value1")), occur).Add(new FieldExistsQuery("vector"), Occur.Filter).Build();
                int count = searcher.Count(booleanQuery);
                AssertThat(count, LessThanOrEqualTo(numVectors));
                if (allDocsHaveVector)
                {
                    AssertEquals(numDocs / 2, count);
                }
            }
        }
    }

    public virtual void TestKnnVectorFieldExistsButNoDocsHaveField()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            // 1st segment has the field, but 2nd one does not
            Document doc = new Document();
            doc.Add(new KnnFloatVectorField("vector", RandomVector(3)));
            iw.AddDocument(doc);
            iw.Commit();
            iw.AddDocument(new Document());
            iw.Commit();
            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                AssertEquals(1, searcher.Count(new FieldExistsQuery("vector")));
            }
        }
    }

    private float[] RandomVector(int dim)
    {
        float[] v = new float[dim];
        for (int i = 0; i < dim; i++)
        {
            v[i] = Random().NextFloat();
        }

        VectorUtil.L2normalize(v);
        return v;
    }

    public virtual void TestDeleteDocValues()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            int numDocs = AtLeast(100);
            bool allDocsHaveValue = Random().NextBoolean();
            BitSet docWithValue = new FixedBitSet(numDocs);
            for (int i = 0; i < numDocs; ++i)
            {
                Document doc = new Document();
                if (allDocsHaveValue || Random().NextBoolean())
                {
                    doc.Add(NumericDocValuesField.IndexedField("num", i));
                    docWithValue.Set(i);
                }

                doc.Add(new StringField("id", Convert.ToString(i), Field.Store.No));
                iw.AddDocument(doc);
            }

            if (Random().NextBoolean())
            {
                int numDeleted = Random().NextInt(numDocs) + 1;
                for (int i = 0; i < numDeleted; ++i)
                {
                    int id = Random().NextInt(numDocs);
                    iw.DeleteDocuments(new Term("id", Convert.ToString(id)));
                    docWithValue.Clear(id);
                }
            }

            using (IndexReader reader = iw.GetReader())
            {
                IndexSearcher searcher = NewSearcher(reader);
                int count = searcher.Count(new FieldExistsQuery("num"));
                AssertEquals(docWithValue.Cardinality(), count);
            }
        }
    }

    public virtual void TestDeleteAllPointDocs()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            Document doc = new Document();
            doc.Add(new StringField("id", "0", Field.Store.No));
            doc.Add(new LongPoint("long", 17));
            doc.Add(new NumericDocValuesField("long", 17));
            iw.AddDocument(doc);
            // add another document before the flush, otherwise the segment only has the document that
            // we are going to delete and the merge simply ignores the segment without carrying over its
            // field infos
            iw.AddDocument(new Document());
            // make sure there are two segments or force merge will be a no-op
            iw.Flush();
            iw.AddDocument(new Document());
            iw.Commit();
            iw.DeleteDocuments(new Term("id", "0"));
            iw.ForceMerge(1);
            using (IndexReader reader = iw.GetReader())
            {
                AssertThat(reader.Leaves, HasSize(1));
                AssertFalse(reader.HasDeletions);
                IndexSearcher searcher = NewSearcher(reader);
                AssertEquals(0, searcher.Count(new FieldExistsQuery("long")));
            }
        }
    }

    public virtual void TestDeleteAllTermDocs()
    {
        using (Directory dir = NewDirectory())
        using (RandomIndexWriter iw = new RandomIndexWriter(Random(), dir))
        {
            Document doc = new Document();
            doc.Add(new StringField("id", "0", Field.Store.No));
            doc.Add(new StringField("str", "foo", Field.Store.No));
            doc.Add(new SortedDocValuesField("str", new BytesRef("foo")));
            iw.AddDocument(doc);
            // add another document before the flush, otherwise the segment only has the document that
            // we are going to delete and the merge simply ignores the segment without carrying over its
            // field infos
            iw.AddDocument(new Document());
            // make sure there are two segments or force merge will be a no-op
            iw.Flush();
            iw.AddDocument(new Document());
            iw.Commit();
            iw.DeleteDocuments(new Term("id", "0"));
            iw.ForceMerge(1);
            using (IndexReader reader = iw.GetReader())
            {
                AssertThat(reader.Leaves, HasSize(1));
                AssertFalse(reader.HasDeletions);
                IndexSearcher searcher = NewSearcher(reader);
                AssertEquals(0, searcher.Count(new FieldExistsQuery("str")));
            }
        }
    }

    private void AssertSameMatches(IndexSearcher searcher, Query q1, Query q2, bool scores)
    {
        int maxDoc = searcher.IndexReader.MaxDoc;
        TopDocs td1 = searcher.Search(q1, maxDoc, scores ? Sort.Relevance : Sort.Indexorder);
        TopDocs td2 = searcher.Search(q2, maxDoc, scores ? Sort.Relevance : Sort.Indexorder);
        AssertEquals(td1.TotalHits.Value, td2.TotalHits.Value);
        for (int i = 0; i < td1.ScoreDocs.Length; ++i)
        {
            AssertEquals(td1.ScoreDocs[i].Doc, td2.ScoreDocs[i].Doc);
            if (scores)
            {
                AssertEquals(td1.ScoreDocs[i].Score, td2.ScoreDocs[i].Score, 10E-7);
            }
        }
    }

    private void AssertSameCount(IndexReader reader, IndexSearcher searcher, string field, int numMatchingDocs)
    {
        Query testQuery = new FieldExistsQuery(field);
        AssertEquals(searcher.Count(testQuery), numMatchingDocs);
        Weight weight = searcher.CreateWeight(testQuery, ScoreMode.Complete, 1);
        AssertEquals(weight.Count(reader.Leaves[0]), numMatchingDocs);
    }

    /// <summary>
    /// When every document in a segment has a doc values field and some documents are deleted, Count()
    /// should still return the number of live docs in O(1) instead of falling back to iteration.
    /// </summary>
    public virtual void TestDocValuesCountWithDeletionsAllDocsHaveField()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(20);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            // Use IndexedField to ensure a DocValuesSkipper is available, which provides
            // an exact doc count for doc values that we can use even with deletions.
            doc.Add(NumericDocValuesField.IndexedField("dv", i));
            doc.Add(new StringField("id", JavaText.Format(i), Field.Store.No));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        // Delete some documents, but every remaining doc still has the field
        w.w.Config.MergePolicy = NoMergePolicy.Instance;
        w.DeleteDocuments(new Term("id", "0"));
        w.DeleteDocuments(new Term("id", "1"));

        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        AssertTrue("Expected deletions in the segment", reader.HasDeletions);
        AssertEquals(1, reader.Leaves.Count);

        Query query = new FieldExistsQuery("dv");
        Weight weight = searcher.CreateWeight(query, ScoreMode.Complete, 1);
        // All docs had the field, so even with deletions we can count in O(1)
        int count = weight.Count(reader.Leaves[0]);
        AssertEquals(reader.NumDocs, count);
        AssertEquals(numDocs - 2, count);

        IOUtils.Dispose(reader, w, dir);
    }

    /// <summary>
    /// When every document in a segment has a vector field and some documents are deleted, Count()
    /// should still return the number of live docs in O(1) instead of falling back to iteration.
    /// </summary>
    public virtual void TestVectorCountWithDeletionsAllDocsHaveField()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(20);
        for (int i = 0; i < numDocs; i++)
        {
            Document doc = new Document();
            float[] vector = new float[] { i + 1, i + 2, i + 3, i + 4 };
            VectorUtil.L2normalize(vector);
            doc.Add(new KnnFloatVectorField("vector", vector));
            doc.Add(new StringField("id", JavaText.Format(i), Field.Store.No));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        w.w.Config.MergePolicy = NoMergePolicy.Instance;
        w.DeleteDocuments(new Term("id", "0"));

        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        AssertTrue("Expected deletions in the segment", reader.HasDeletions);
        AssertEquals(1, reader.Leaves.Count);

        Query query = new FieldExistsQuery("vector");
        Weight weight = searcher.CreateWeight(query, ScoreMode.Complete, 1);
        // All docs had the vector field, so even with deletions we can count in O(1)
        int count = weight.Count(reader.Leaves[0]);
        AssertEquals(reader.NumDocs, count);
        AssertEquals(numDocs - 1, count);

        IOUtils.Dispose(reader, w, dir);
    }
}
