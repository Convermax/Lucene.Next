using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Search.Join;

public class TestParentsChildrenBlockJoinQuery : LuceneTestCase
{
    private static RandomIndexWriter CreateIndexWriter(Directory dir)
    {
        // We need a merge policy that merges segments sequentially.
        // Most tests here merge down to a single segment and assume the order of documents in the
        // segment
        // matches the order in which they were added.
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        return new RandomIndexWriter(Random(), dir, iwc);
    }

    public virtual void TestEmptyIndex()
    {
        // No documents to index, just test the query execution
        Test(new TestDoc[0][], new int[0], 10);
    }

    public virtual void TestOnlyParentDocs()
    {
        // Only parent documents, no children
        TestDoc[][] blocks = new TestDoc[][] { new TestDoc[] { new TestDoc("parent", true, 0) }, new TestDoc[] { new TestDoc("parent", true, 1) }, new TestDoc[] { new TestDoc("parent", true, 2) } };
        int[] expectedDocIds = new int[0];
        Test(blocks, expectedDocIds, 10);
    }

    public virtual void TestFirstParentWithoutChild()
    {
        // First parent has no children, but the second parent has two children
        TestDoc[][] blocks = new TestDoc[][] { new TestDoc[] { new TestDoc("parent", true, 0) }, new TestDoc[] { new TestDoc("child", true, 1), new TestDoc("child", true, 2), new TestDoc("parent", true, 3) } };
        int[] expectedDocIds = new int[] { 1, 2 };
        Test(blocks, expectedDocIds, 10);
    }

    public virtual void TestWithRandomizedIndex()
    {
        for (int i = 0; i < 10; i++)
        {
            // Run multiple iterations to ensure randomness
            if (Verbose)
            {
                JavaSystem.Out.Println("Running randomized test iteration: " + i);
            }

            RunRandomizedTest();
        }
    }

    private void RunRandomizedTest()
    {
        // Random child limit between 1 and 10
        int childLimitPerParent = 1 + Random().NextInt(10);

        // Create at least 100 parents
        int numParents = AtLeast(100);
        int docId = 0;

        // Array to store test documents: each parent and its children
        TestDoc[][] testDocs = new TestDoc[numParents][];

        // List to store expected matching document IDs
        IList<int> expectedMatches = new List<int>();
        for (int parentIdx = 0; parentIdx < numParents; parentIdx++)
        {
            // Randomly decide if parent matches
            bool matchingParent = Random().NextBoolean();

            // Random number of children (0-19)
            int numChildren = Random().NextInt(20);
            testDocs[parentIdx] = new TestDoc[numChildren + 1]; // +1 for parent

            int matchingChildrenCount = 0;

            // Create children
            for (int childIdx = 0; childIdx < numChildren; childIdx++)
            {
                // Randomly decide if child matches
                bool matchingChild = Random().NextBoolean();
                testDocs[parentIdx][childIdx] = new TestDoc("child", matchingChild, docId);

                // If both parent and child match, and we haven't exceeded child limit
                if (matchingChild && matchingParent)
                {
                    matchingChildrenCount++;
                    if (matchingChildrenCount <= childLimitPerParent)
                    {
                        expectedMatches.Add(docId);
                    }
                }

                docId++;
            }

            // Add parent document
            testDocs[parentIdx][numChildren] = new TestDoc("parent", matchingParent, docId);
            docId++;
        }

        // Convert expected matches to array and run test
        int[] expectedMatchArray = expectedMatches.ToArray();
        Test(testDocs, expectedMatchArray, childLimitPerParent);
    }

    public virtual void TestAdvance()
    {
        // Create test blocks with specific structure to test advance()
        TestDoc[][] blocks = new TestDoc[3][];

        // Block 0: 2 children + 1 parent (parent matches)
        blocks[0] = new TestDoc[3];
        blocks[0][0] = new TestDoc("child", true, 0); // docId=0
        blocks[0][1] = new TestDoc("child", true, 1); // docId=1
        blocks[0][2] = new TestDoc("parent", true, 2); // docId=2

        // Block 1: 3 children + 1 parent (parent matches)
        blocks[1] = new TestDoc[4];
        blocks[1][0] = new TestDoc("child", true, 3); // docId=3
        blocks[1][1] = new TestDoc("child", true, 4); // docId=4
        blocks[1][2] = new TestDoc("child", true, 5); // docId=5
        blocks[1][3] = new TestDoc("parent", true, 6); // docId=6

        // Block 2: 2 children + 1 parent (parent matches)
        blocks[2] = new TestDoc[3];
        blocks[2][0] = new TestDoc("child", true, 7); // docId=7
        blocks[2][1] = new TestDoc("child", true, 8); // docId=8
        blocks[2][2] = new TestDoc("parent", true, 9); // docId=9
        Directory dir = NewDirectory();
        RandomIndexWriter writer = CreateIndexWriter(dir);

        // Add documents
        IList<Document> docs = new List<Document>();
        foreach (TestDoc[] block in blocks)
        {
            foreach (TestDoc doc in block)
            {
                docs.Add(doc.ToDocument());
            }

            writer.AddDocuments(docs);
            docs.Clear();
        }

        writer.Commit();
        writer.ForceMerge(1);

        IndexReader reader = writer.GetReader();
        writer.Dispose();

        // Do not use Concurrency.INTRA_SEGMENT as that would break childLimitPerParent counting
        IndexSearcher searcher = NewSearcher(reader, false, false, Concurrency.None);
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "parent")));
        CheckJoinIndex.Check(reader, parentFilter);
        Query parentQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("value", "match")), Occur.Must).Add(new TermQuery(new Term("type", "parent")), Occur.Must).Build();
        Query childQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("value", "match")), Occur.Must).Add(new TermQuery(new Term("type", "child")), Occur.Must).Build();

        ParentsChildrenBlockJoinQuery query = new ParentsChildrenBlockJoinQuery(parentFilter, parentQuery, childQuery, 2);

        // Test advance() functionality
        Weight weight = searcher.CreateWeight(searcher.Rewrite(query), Lucene.Search.ScoreMode.Complete, 1);
        Scorer scorer = weight.GetScorer(reader.Leaves.GetFirst());
        if (Asserts.Enabled && !(scorer != null))
            throw new InvalidOperationException("scorer!=null");
        DocIdSetIterator it = scorer.GetIterator();

        // Test advance to doc 3 (should skip to first child of second parent)
        AssertEquals(3, it.Advance(3));

        // Test advance to doc 7 (should skip to first child of third parent)
        AssertEquals(7, it.Advance(7));

        // Test advance beyond last document
        AssertEquals(DocIdSetIterator.NoMoreDocs, it.Advance(10));

        reader.Dispose();
        dir.Dispose();
    }

    private void Test(TestDoc[][] blocks, int[] expectedDocIds, int childLimitPerParent)
    {
        Directory dir = NewDirectory();
        RandomIndexWriter writer = CreateIndexWriter(dir);

        // Add documents based on test case
        IList<Document> docs = new List<Document>();
        foreach (TestDoc[] block in blocks)
        {
            foreach (TestDoc doc in block)
            {
                Document document = doc.ToDocument();
                docs.Add(document);
            }

            writer.AddDocuments(docs);
            docs.Clear();
        }

        writer.Commit();
        writer.ForceMerge(1);

        IndexReader reader = writer.GetReader();
        writer.Dispose();

        // Do not use Concurrency.INTRA_SEGMENT as that would break childLimitPerParent counting
        IndexSearcher searcher = NewSearcher(reader, false, false, Concurrency.None);
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "parent")));
        CheckJoinIndex.Check(reader, parentFilter);
        Query parentQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("value", "match")), Occur.Must).Add(new TermQuery(new Term("type", "parent")), Occur.Must).Build();
        Query childQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("value", "match")), Occur.Must).Add(new TermQuery(new Term("type", "child")), Occur.Must).Build();

        ParentsChildrenBlockJoinQuery query = new ParentsChildrenBlockJoinQuery(parentFilter, parentQuery, childQuery, childLimitPerParent);

        TopDocs results = searcher.Search(query, (expectedDocIds.Length + 1) * 2);

        try
        {
            AssertEquals(expectedDocIds.Length, results.TotalHits.Value);
            HashSet<int> expectedDocIdSet = expectedDocIds.ToHashSet();

            // Verify the matching documents
            foreach (ScoreDoc scoreDoc in results.ScoreDocs)
            {
                Document doc = reader.GetStoredFields().GetDocument(scoreDoc.Doc);
                string type = Objects.RequireNonNull(doc.GetField("type")).StringValue;
                int id = Objects.RequireNonNull(doc.GetField("ID")).NumericValue.IntValue;
                AssertEquals("child", type); // All results should be children
                AssertTrue(expectedDocIdSet.Contains(id));
            }
        }
        catch (Xunit.Sdk.XunitException)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("Test failed. Document structure:");
                JavaSystem.Out.Println(VisualizeTestDocs(blocks));
                JavaSystem.Out.Println("Child limit per parent: " + childLimitPerParent);
                JavaSystem.Out.Println("Expected docIds: " + Arrays.ToString(expectedDocIds));
                JavaSystem.Out.Println("Actual hits: " + results.TotalHits.Value);

                // Get actual docIds
                int[] actualDocIds = new int[results.ScoreDocs.Length];
                int i = 0;
                foreach (ScoreDoc scoreDoc in results.ScoreDocs)
                {
                    Document doc = reader.GetStoredFields().GetDocument(scoreDoc.Doc);
                    int id = Objects.RequireNonNull(doc.GetField("ID")).NumericValue.IntValue;
                    actualDocIds[i++] = id;
                }

                JavaSystem.Out.Println("Actual docIds: " + Arrays.ToString(actualDocIds));

                // Compare expected vs actual
                HashSet<int> expected = expectedDocIds.ToHashSet();
                HashSet<int> actual = actualDocIds.ToHashSet();

                HashSet<int> missing = new HashSet<int>(expected);
                missing.RemoveAll(actual);
                if (!missing.IsEmpty())
                {
                    JavaSystem.Out.Println("Missing expected docIds: " + missing);
                }

                HashSet<int> unexpected = new HashSet<int>(actual);
                unexpected.RemoveAll(expected);
                if (!unexpected.IsEmpty())
                {
                    JavaSystem.Out.Println("Unexpected docIds: " + unexpected);
                }
            }

            throw;
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestInvalidChildLimit()
    {
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "parent")));
        Query parentQuery = new TermQuery(new Term("value", "parent"));
        Query childQuery = new TermQuery(new Term("type", "child"));

        ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), () => new ParentsChildrenBlockJoinQuery(parentFilter, parentQuery, childQuery, 0));
        AssertTrue(e.GetMessage().Contains("childLimitPerParent must be > 0"));
    }

    public virtual void TestExplain()
    {
        // Create test blocks with specific structure to test explain()
        TestDoc[][] blocks = new TestDoc[2][];

        // Block 0: 2 children + 1 parent (parent matches)
        blocks[0] = new TestDoc[3];
        blocks[0][0] = new TestDoc("child", true, 0); // docId=0
        blocks[0][1] = new TestDoc("child", true, 1); // docId=1
        blocks[0][2] = new TestDoc("parent", true, 2); // docId=2

        // Block 1: 2 children + 1 parent (parent matches)
        blocks[1] = new TestDoc[3];
        blocks[1][0] = new TestDoc("child", true, 3); // docId=3
        blocks[1][1] = new TestDoc("child", false, 4); // docId=4
        blocks[1][2] = new TestDoc("parent", true, 5); // docId=5

        Directory dir = NewDirectory();
        RandomIndexWriter writer = CreateIndexWriter(dir);

        // Add documents
        IList<Document> docs = new List<Document>();
        foreach (TestDoc[] block in blocks)
        {
            foreach (TestDoc doc in block)
            {
                docs.Add(doc.ToDocument());
            }

            writer.AddDocuments(docs);
            docs.Clear();
        }

        writer.Commit();
        writer.ForceMerge(1);

        IndexReader reader = writer.GetReader();
        writer.Dispose();

        // Do not use Concurrency.INTRA_SEGMENT as that would break childLimitPerParent counting
        IndexSearcher searcher = NewSearcher(reader, false, false, Concurrency.None);
        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "parent")));
        CheckJoinIndex.Check(reader, parentFilter);
        Query parentQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("value", "match")), Occur.Must).Add(new TermQuery(new Term("type", "parent")), Occur.Must).Build();
        Query childQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("value", "match")), Occur.Must).Add(new TermQuery(new Term("type", "child")), Occur.Must).Build();

        ParentsChildrenBlockJoinQuery query = new ParentsChildrenBlockJoinQuery(parentFilter, parentQuery, childQuery, 2);

        // Test explain for a matching child document
        Explanation explanation = searcher.Explain(query, 0);
        if (Verbose)
        {
            JavaSystem.Out.Println("Explanation for matching child document:");
            JavaSystem.Out.Println(explanation);
        }

        AssertTrue(explanation.IsMatch);

        // Test explain for a non-matching child document
        // Add a non-matching child
        explanation = searcher.Explain(query, 4);
        AssertFalse(explanation.IsMatch);

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestIntraSegmentConcurrencyNotSupported()
    {
        // Create test blocks with specific structure - using a larger number of documents
        int numParents = AtLeast(1000); // Create at least 1000 parents to ensure large segment
        TestDoc[][] blocks = new TestDoc[numParents][];

        int docId = 0;
        for (int parentIdx = 0; parentIdx < numParents; parentIdx++)
        {
            // Each parent has 5 children
            blocks[parentIdx] = new TestDoc[6]; // 5 children + 1 parent

            // Add children
            for (int childIdx = 0; childIdx < 5; childIdx++)
            {
                blocks[parentIdx][childIdx] = new TestDoc("child", true, docId++);
            }
            // Add parent
            blocks[parentIdx][5] = new TestDoc("parent", true, docId++);
        }

        Directory dir = NewDirectory();
        RandomIndexWriter writer = CreateIndexWriter(dir);

        // Add documents
        IList<Document> docs = new List<Document>();
        foreach (TestDoc[] block in blocks)
        {
            foreach (TestDoc doc in block)
            {
                docs.Add(doc.ToDocument());
            }

            writer.AddDocuments(docs);
            docs.Clear();
        }

        writer.Commit();
        writer.ForceMerge(1); // Force merge to ensure we have one large segment

        IndexReader reader = writer.GetReader();
        writer.Dispose();

        IBitSetProducer parentFilter = new QueryBitSetProducer(new TermQuery(new Term("type", "parent")));
        CheckJoinIndex.Check(reader, parentFilter);
        Query parentQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("value", "match")), Occur.Must).Add(new TermQuery(new Term("type", "parent")), Occur.Must).Build();
        Query childQuery = new BooleanQuery.Builder().Add(new TermQuery(new Term("value", "match")), Occur.Must).Add(new TermQuery(new Term("type", "child")), Occur.Must).Build();

        ParentsChildrenBlockJoinQuery query = new ParentsChildrenBlockJoinQuery(parentFilter, parentQuery, childQuery, 2);

        for (int i = 0; i < 10; i++)
        {
            // Verify that searching with IntraSegment concurrency throws the expected exception
            // Note that there are still randomness on whether to slice a single segment, thus we are
            // running the test 10 times
            // And only assert for exception if there are multiple slices
            IndexSearcher searcher = NewSearcher(reader, false, false, Concurrency.IntraSegment);
            IndexSearcher.LeafSlice[] leafSlices = searcher.Slices;
            if (leafSlices.Length > 1)
            {
                InvalidOperationException e = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => searcher.Search(query, 10));
                AssertTrue(e.GetMessage().Contains("ParentsChildrenBlockJoinQuery does not support intraSegment concurrency."));
            }
        }

        reader.Dispose();
        dir.Dispose();
    }

    private record TestDoc(string Type, bool IsMatch, int DocID)
    {
        internal virtual Document ToDocument()
        {
            Document doc = new Document();
            doc.Add(new StringField("type", Type, Field.Store.Yes));
            doc.Add(new StoredField("ID", DocID));
            if (IsMatch)
            {
                doc.Add(new StringField("value", "match", Field.Store.Yes));
            }
            else
            {
                doc.Add(new StringField("value", "nomatch", Field.Store.Yes));
            }

            return doc;
        }

        public override string ToString()
        {
            return Type + "(" + (IsMatch ? "match" : "nomatch") + ")";
        }
    }

    private string VisualizeTestDocs(TestDoc[][] blocks)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("Test Documents Structure:\n");
        int docId = 0;
        for (int i = 0; i < blocks.Length; i++)
        {
            sb.Append("Block ").Append(i).Append(":\n");
            foreach (TestDoc doc in blocks[i])
            {
                sb.Append("  docId=").Append(docId++).Append(": ").Append(doc).Append("\n");
            }
        }

        return sb.ToString();
    }
}
