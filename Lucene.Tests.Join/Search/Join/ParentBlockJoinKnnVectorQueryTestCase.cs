using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Search.Join;

public abstract class ParentBlockJoinKnnVectorQueryTestCase : LuceneTestCase
{
    internal static string EncodeInts(int[] i)
    {
        return Arrays.ToString(i);
    }

    internal static IBitSetProducer ParentFilter(IndexReader r)
    {
        // Create a filter that defines "parent" documents in the index
        IBitSetProducer parentsFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "_parent")));
        CheckJoinIndex.Check(r, parentsFilter);
        return parentsFilter;
    }

    internal virtual Document MakeParent(int[] children)
    {
        Document parent = new Document();
        parent.Add(NewStringField("docType", "_parent", Field.Store.No));
        parent.Add(NewStringField("id", EncodeInts(children), Field.Store.Yes));
        return parent;
    }

    internal abstract float[] RandomVector(int dim);

    internal abstract Query GetParentJoinKnnQuery(string fieldName, float[] queryVector, Query childFilter, int k, IBitSetProducer parentBitSet);

    public virtual void TestEmptyIndex()
    {
        using (Directory indexStore = GetIndexStore("field"))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query kvq = GetParentJoinKnnQuery("field", new float[] { 1, 2 }, null, 2, new QueryBitSetProducer(new TermQuery(new Term("docType", "_parent"))));
            AssertMatches(searcher, kvq, 0);
            Query q = searcher.Rewrite(kvq);
            AssertTrue(q is MatchNoDocsQuery);
        }
    }

    public virtual void TestIndexWithNoVectorsNorParents()
    {
        using (Directory d = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewMergePolicy(Random(), false);
            using (IndexWriter w = new IndexWriter(d, iwc))
            {
                // Add some documents without a vector
                for (int i = 0; i < 5; i++)
                {
                    Document doc = new Document();
                    doc.Add(new StringField("other", "value", Field.Store.No));
                    w.AddDocument(doc);
                }
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                // Create parent filter directly, tests use "check" to verify parentIds exist. Production
                // may not verify we handle it gracefully
                IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "_parent")));
                Query query = GetParentJoinKnnQuery("field", new float[] { 2, 2 }, null, 3, parentFilter);
                TopDocs topDocs = searcher.Search(query, 3);
                AssertEquals(0, topDocs.TotalHits.Value);
                AssertEquals(0, topDocs.ScoreDocs.Length);

                // Test with match_all filter and large k to test exact search
                query = GetParentJoinKnnQuery("field", new float[] { 2, 2 }, MatchAllDocsQuery.Instance, 10, parentFilter);
                topDocs = searcher.Search(query, 3);
                AssertEquals(0, topDocs.TotalHits.Value);
                AssertEquals(0, topDocs.ScoreDocs.Length);
            }
        }
    }

    public virtual void TestIndexWithNoParents()
    {
        using (Directory d = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewMergePolicy(Random(), false);
            using (IndexWriter w = new IndexWriter(d, iwc))
            {
                for (int i = 0; i < 3; ++i)
                {
                    Document doc = new Document();
                    doc.Add(GetKnnVectorField("field", new float[] { 2, 2 }));
                    doc.Add(NewStringField("id", JavaText.Format(i), Field.Store.Yes));
                    w.AddDocument(doc);
                }
                // Add some documents without a vector
                for (int i = 0; i < 5; i++)
                {
                    Document doc = new Document();
                    doc.Add(new StringField("other", "value", Field.Store.No));
                    w.AddDocument(doc);
                }
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                // Create parent filter directly, tests use "check" to verify parentIds exist. Production
                // may not
                // verify we handle it gracefully
                IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "_parent")));
                Query query = GetParentJoinKnnQuery("field", new float[] { 2, 2 }, null, 3, parentFilter);
                TopDocs topDocs = searcher.Search(query, 3);
                AssertEquals(0, topDocs.TotalHits.Value);
                AssertEquals(0, topDocs.ScoreDocs.Length);

                // Test with match_all filter and large k to test exact search
                query = GetParentJoinKnnQuery("field", new float[] { 2, 2 }, MatchAllDocsQuery.Instance, 10, parentFilter);
                topDocs = searcher.Search(query, 3);
                AssertEquals(0, topDocs.TotalHits.Value);
                AssertEquals(0, topDocs.ScoreDocs.Length);
            }
        }
    }

    public virtual void TestFilterWithNoVectorMatches()
    {
        using (Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IndexSearcher searcher = NewSearcher(reader);
            Query filter = new TermQuery(new Term("other", "value"));
            IBitSetProducer parentFilter = ParentFilter(reader);
            Query kvq = GetParentJoinKnnQuery("field", new float[] { 1, 2 }, filter, 2, parentFilter);
            TopDocs topDocs = searcher.Search(kvq, 3);
            AssertEquals(0, topDocs.TotalHits.Value);
        }
    }

    public virtual void TestScoringWithMultipleChildren()
    {
        using (Directory d = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.Codec = TestUtil.GetDefaultCodec();
            iwc.MergePolicy = NewMergePolicy(Random(), false);
            using (IndexWriter w = new IndexWriter(d, iwc))
            {
                IList<Document> toAdd = new List<Document>();
                for (int j = 1; j <= 5; j++)
                {
                    Document doc = new Document();
                    doc.Add(GetKnnVectorField("field", new float[] { j, j }));
                    doc.Add(NewStringField("id", JavaText.Format(j), Field.Store.Yes));
                    toAdd.Add(doc);
                }

                toAdd.Add(MakeParent(new int[] { 1, 2, 3, 4, 5 }));
                w.AddDocuments(toAdd);

                toAdd = new List<Document>();
                for (int j = 7; j <= 11; j++)
                {
                    Document doc = new Document();
                    doc.Add(GetKnnVectorField("field", new float[] { j, j }));
                    doc.Add(NewStringField("id", JavaText.Format(j), Field.Store.Yes));
                    toAdd.Add(doc);
                }

                toAdd.Add(MakeParent(new int[] { 6, 7, 8, 9, 10 }));
                w.AddDocuments(toAdd);
                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                AssertEquals(1, reader.Leaves.Count);
                IndexSearcher searcher = new IndexSearcher(reader);
                IBitSetProducer parentFilter = ParentFilter(searcher.IndexReader);
                Query query = GetParentJoinKnnQuery("field", new float[] { 2, 2 }, null, 3, parentFilter);
                AssertScorerResults(searcher, query, new float[] { 1F, 1F / 51F }, new string[] { "2", "7" }, 2);

                query = GetParentJoinKnnQuery("field", new float[] { 6, 6 }, null, 3, parentFilter);
                AssertScorerResults(searcher, query, new float[] { 1F / 3F, 1F / 3F }, new string[] { "5", "7" }, 2);
                query = GetParentJoinKnnQuery("field", new float[] { 6, 6 }, MatchAllDocsQuery.Instance, 20, parentFilter);
                AssertScorerResults(searcher, query, new float[] { 1F / 3F, 1F / 3F }, new string[] { "5", "7" }, 2);

                query = GetParentJoinKnnQuery("field", new float[] { 6, 6 }, MatchAllDocsQuery.Instance, 1, parentFilter);
                AssertScorerResults(searcher, query, new float[] { 1F / 3F, 1F / 3F }, new string[] { "5", "7" }, 1);
            }
        }
    }

    /// <summary>
    /// Test that when vectors are abnormally distributed among segments, we still find the top K
    /// </summary>
    public virtual void TestSkewedIndex()
    {
        /* We have to choose the numbers carefully here so that some segment has more than the expected
        * number of top K documents, but no more than K documents in total (otherwise we might occasionally
        * randomly fail to find one).
        */
        using (Directory d = NewDirectory())
        {
            using (IndexWriter w = new IndexWriter(d, new IndexWriterConfig() { Codec = TestUtil.GetDefaultCodec() }))
            {
                int r = 0;
                for (int i = 0; i < 5; i++)
                {
                    for (int j = 0; j < 5; j++)
                    {
                        IList<Document> toAdd = new List<Document>();
                        Document doc = new Document();
                        doc.Add(GetKnnVectorField("field", new float[] { r, r }));
                        doc.Add(NewStringField("id", JavaText.Format(r), Field.Store.Yes));
                        toAdd.Add(doc);
                        toAdd.Add(MakeParent(new int[] { r }));
                        w.AddDocuments(toAdd);
                        ++r;
                    }

                    w.Flush();
                }
            }

            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IndexSearcher searcher = NewSearcher(reader);
                TopDocs results = searcher.Search(GetParentJoinKnnQuery("field", new float[] { 0, 0 }, null, 8, ParentFilter(searcher.IndexReader)), 10);
                AssertEquals(8, results.ScoreDocs.Length);
                AssertIdMatches(reader, "0", results.ScoreDocs[0].Doc);
                AssertIdMatches(reader, "7", results.ScoreDocs[7].Doc);

                // test some results in the middle of the sequence - also tests docid tiebreaking
                results = searcher.Search(GetParentJoinKnnQuery("field", new float[] { 10, 10 }, null, 8, ParentFilter(searcher.IndexReader)), 10);
                AssertEquals(8, results.ScoreDocs.Length);
                AssertIdMatches(reader, "10", results.ScoreDocs[0].Doc);
                AssertIdMatches(reader, "6", results.ScoreDocs[7].Doc);
            }
        }
    }

    /// <summary>
    /// Test that the query times out correctly.
    /// </summary>
    public virtual void TestTimeout()
    {
        using (Directory indexStore = GetIndexStore("field", new float[] { 0, 1 }, new float[] { 1, 2 }, new float[] { 0, 0 }))
        using (IndexReader reader = DirectoryReader.Open(indexStore))
        {
            IBitSetProducer parentFilter = ParentFilter(reader);
            IndexSearcher searcher = NewSearcher(reader);

            Query query = GetParentJoinKnnQuery("field", new float[] { 1, 2 }, null, 2, parentFilter);
            Query exactQuery = GetParentJoinKnnQuery("field", new float[] { 1, 2 }, MatchAllDocsQuery.Instance, 10, parentFilter);

            AssertEquals(2, searcher.Count(query)); // Expect some results without timeout
            AssertEquals(3, searcher.Count(exactQuery)); // Same for exact search

            searcher.Timeout = () => true; // Immediately timeout
            AssertEquals(0, searcher.Count(query)); // Expect no results with the timeout
            AssertEquals(0, searcher.Count(exactQuery)); // Same for exact search

            searcher.Timeout = new CountingQueryTimeout(1).ShouldExit; // Only score 1 parent
            // Note: We get partial results when the HNSW graph has 1 layer, but no results for > 1 layer
            // because the timeout is exhausted while finding the best entry node for the last level
            AssertThat(searcher.Count(query), MatcherAssert.Matchers.LessThanOrEqualTo(1));

            searcher.Timeout = new CountingQueryTimeout(1).ShouldExit; // Only score 1 parent
            AssertThat(searcher.Count(exactQuery), MatcherAssert.Matchers.LessThanOrEqualTo(1));
        }
    }

    internal virtual Directory GetIndexStore(string field, params float[][] contents)
    {
        Directory indexStore = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), indexStore, iwc);
        for (int i = 0; i < contents.Length; ++i)
        {
            IList<Document> toAdd = new List<Document>();
            Document doc = new Document();
            doc.Add(GetKnnVectorField(field, contents[i]));
            doc.Add(NewStringField("id", JavaText.Format(i), Field.Store.Yes));
            toAdd.Add(doc);
            toAdd.Add(MakeParent(new int[] { i }));
            writer.AddDocuments(toAdd);
        }
        // Add some documents without a vector
        for (int i = 0; i < 5; i++)
        {
            IList<Document> toAdd = new List<Document>();
            Document doc = new Document();
            doc.Add(new StringField("other", "value", Field.Store.No));
            toAdd.Add(doc);
            toAdd.Add(MakeParent(new int[0]));
            writer.AddDocuments(toAdd);
        }

        writer.Dispose();
        return indexStore;
    }

    // @Override
    internal abstract Field GetKnnVectorField(string name, float[] vector);

    internal abstract Field GetKnnVectorField(string name, float[] vector, VectorSimilarityFunction vectorSimilarityFunction);

    private void AssertMatches(IndexSearcher searcher, Query q, int expectedMatches)
    {
        ScoreDoc[] result = searcher.Search(q, 1000).ScoreDocs;
        AssertEquals(expectedMatches, result.Length);
    }

    internal virtual void AssertIdMatches(IndexReader reader, string expectedId, int docId)
    {
        string actualId = reader.GetStoredFields().GetDocument(docId).Get("id");
        AssertEquals(expectedId, actualId);
    }

    internal virtual void AssertScorerResults(IndexSearcher searcher, Query query, float[] possibleScores, string[] possibleIds, int count)
    {
        IndexReader reader = searcher.IndexReader;
        Query rewritten = query.Rewrite(searcher);
        Weight weight = searcher.CreateWeight(rewritten, Lucene.Search.ScoreMode.Complete, 1);
        Scorer scorer = weight.GetScorer(searcher.IndexReader.Leaves[0]);
        // prior to advancing, score is undefined
        AssertEquals(-1, scorer.DocID);
        ExpectThrows<IndexOutOfRangeException>(typeof(IndexOutOfRangeException), () => scorer.Score());
        DocIdSetIterator it = scorer.GetIterator();
        Dictionary<string, float> idToScore = Enumerable.Range(0, possibleIds.Length).ToDictionary(i => possibleIds[i], i => possibleScores[i]);
        for (int i = 0; i < count; i++)
        {
            int docId = it.NextDoc();
            AssertNotEquals(NoMoreDocs, docId);
            string actualId = reader.GetStoredFields().GetDocument(docId).Get("id");
            AssertTrue(idToScore.ContainsKey(actualId));
            AssertEquals(idToScore[actualId], scorer.Score(), 0.0001);
        }
    }

    private class CountingQueryTimeout
    {
        private int remaining;

        public CountingQueryTimeout(int count)
        {
            remaining = count;
        }

        public virtual bool ShouldExit()
        {
            if (remaining > 0)
            {
                remaining--;
                return false;
            }

            return true;
        }
    }

    public virtual void TestTwoSegments()
    {
        // see https://github.com/apache/lucene/issues/15005
        int dim = Random().NextInt(1, 10);
        using (Directory d = NewDirectory())
        {
            RandomIndexWriter writer = new RandomIndexWriter(Random(), d, NewIndexWriterConfig());
            writer.AddDocuments(CreateFamily("a", 2, dim));
            writer.AddDocuments(CreateFamily("b", 3, dim));
            writer.Commit();
            writer.AddDocuments(CreateFamily("c", 1, dim));
            writer.Dispose();
            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "_parent")));
                IndexSearcher searcher = NewSearcher(reader);
                Query query = GetParentJoinKnnQuery("field", RandomVector(dim), null, 3, parentFilter);
                TopDocs results = searcher.Search(query, 3);
                AssertEquals(3, results.ScoreDocs.Length);
                AssertTrue(results.TotalHits.Value >= results.ScoreDocs.Length);
                HashSet<string> resultParentIds = new HashSet<string>();
                foreach (ScoreDoc scoreDoc in results.ScoreDocs)
                {
                    string parentId = reader.GetStoredFields().GetDocument(scoreDoc.Doc).Get("parentId");
                    AssertFalse(resultParentIds.Contains(parentId));
                    resultParentIds.Add(parentId);
                }

                AssertEquals(new HashSet<string> { "a", "b", "c" }, resultParentIds);
            }
        }
    }

    private IList<Document> CreateFamily(string parentId, int size, int dim)
    {
        IList<Document> family = new List<Document>();
        for (int i = 0; i < size; i++)
        {
            Document doc = new Document();
            doc.Add(GetKnnVectorField("field", RandomVector(dim)));
            doc.Add(new StoredField("parentId", parentId));
            family.Add(doc);
        }

        Document parentDoc = new Document();
        parentDoc.Add(new StringField("docType", "_parent", Field.Store.No));
        family.Add(parentDoc);
        return family;
    }

    /// <summary>
    /// Tests with random vectors, number of documents, etc. Uses RandomIndexWriter.
    /// </summary>
    public virtual void TestRandom()
    {
        int numDocs = AtLeast(100);
        int dimension = AtLeast(5);
        int numIters = AtLeast(10);
        bool everyDocHasAVector = Random().NextBoolean();
        int numParentsWithChildren = 0;
        using (Directory d = NewDirectory())
        {
            RandomIndexWriter w = new RandomIndexWriter(Random(), d);
            for (int i = 0; i < numDocs; i++)
            {
                IList<Document> family = new List<Document>();
                Document doc = new Document();
                if (Random().NextInt(5) == 1)
                {
                    if (family.IsEmpty() == false)
                    {
                        ++numParentsWithChildren;
                        // System.out.println("parent w/children id=" + i);
                        doc.Add(new StoredField("id", JavaText.Format(i)));
                    }
                    else
                    {
                        doc.Add(new StoredField("id", "pnoc" + JavaText.Format(i)));
                    }

                    doc.Add(new StringField("docType", "_parent", Field.Store.No));
                    family.Add(doc);
                    w.AddDocuments(family);
                    family.Clear();
                }
                else if (everyDocHasAVector || Random().NextInt(10) != 2)
                {
                    // NOTE: only child documents are allowed to have a vector!
                    // Otherwise the query's assumptions are invalidated??
                    doc.Add(GetKnnVectorField("field", RandomVector(dimension)));
                    doc.Add(new StoredField("id", "c" + JavaText.Format(i)));
                    family.Add(doc);
                }
            }

            w.Dispose();
            // trailing children with no parent document are dropped
            using (IndexReader reader = DirectoryReader.Open(d))
            {
                IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("docType", "_parent")));
                IndexSearcher searcher = NewSearcher(reader);
                for (int i = 0; i < numIters; i++)
                {
                    int k = Random().NextInt(80) + 1;
                    // TODO: test with child filter
                    Query query = GetParentJoinKnnQuery("field", RandomVector(dimension), null, k, parentFilter);
                    int n = Random().NextInt(100) + 1;
                    TopDocs results = searcher.Search(query, n);
                    int expected = Math.Min(Math.Min(n, k), numParentsWithChildren);
                    // we may get fewer results than requested if there are deletions, but this test doesn't
                    // test that
                    if (Asserts.Enabled && !(reader.HasDeletions == false))
                        throw new InvalidOperationException("reader.HasDeletions==false");
                    /*
                    if (expected != results.scoreDocs.length) {
                    for (ScoreDoc doc : results.scoreDocs) {
                    System.out.println("result id=" + reader.storedFields().document(doc.doc).get("id"));
                    }
                    }
                    `           */
                    AssertEquals(expected, results.ScoreDocs.Length);
                    AssertTrue(results.TotalHits.Value >= results.ScoreDocs.Length);
                    // verify the results are in descending score order
                    float last = float.MaxValue;
                    foreach (ScoreDoc scoreDoc in results.ScoreDocs)
                    {
                        AssertTrue(scoreDoc.Score <= last);
                        last = scoreDoc.Score;
                    }
                }
            }
        }
    }
}
