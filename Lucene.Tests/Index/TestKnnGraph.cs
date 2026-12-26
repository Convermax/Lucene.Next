using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene104;
using Lucene.Codecs.Lucene99;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Hnsw;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.Hnsw.HnswGraphBuilder;

namespace Lucene.Index;

public class TestKnnGraph : LuceneTestCase
{
    private static readonly string KnnGraphField = "vector";
    private static int M = HnswGraphBuilder.DefaultMaxConn;
    private Codec codec;
    private Codec float32Codec;
    private VectorEncoding vectorEncoding;
    private VectorSimilarityFunction similarityFunction;
    public override void SetUp()
    {
        base.SetUp();
        RandSeed = Random().NextLong();
        if (Random().NextBoolean())
        {
            M = Random().NextInt(256) + 3;
        }

        int similarity = Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length - 1) + 1;
        similarityFunction = Enum.GetValues<VectorSimilarityFunction>()[similarity];
        vectorEncoding = RandomVectorEncoding();
        bool quantized = RandomBoolean();
        codec = TestUtil.AlwaysKnnVectorsFormat(quantized ? new Lucene104HnswScalarQuantizedVectorsFormat(M, HnswGraphBuilder.DefaultBeamWidth) : new Lucene99HnswVectorsFormat(M, HnswGraphBuilder.DefaultBeamWidth));
        float32Codec = TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(M, HnswGraphBuilder.DefaultBeamWidth));
    }

    private VectorEncoding RandomVectorEncoding()
    {
        return Enum.GetValues<VectorEncoding>()[Random().NextInt(Enum.GetValues<VectorEncoding>().Length)];
    }

    public override void Dispose()
    {
        base.Dispose();
        M = HnswGraphBuilder.DefaultMaxConn;
    }

    /// <summary>
    /// Basic test of creating documents in a graph
    /// </summary>
    public virtual void TestBasic()
    {
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = codec;
        using (Directory dir = NewDirectory())
        using (IndexWriter iw = new IndexWriter(dir, iwc))
        {
            int numDoc = AtLeast(10);
            int dimension = AtLeast(3);
            float[][] values = new float[numDoc][];
            for (int i = 0; i < numDoc; i++)
            {
                if (Random().NextBoolean())
                {
                    values[i] = RandomVector(dimension);
                }

                Add(iw, i, values[i]);
            }

            AssertConsistentGraph(iw, values);
        }
    }

    public virtual void TestSingleDocument()
    {
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = codec;
        using (Directory dir = NewDirectory())
        using (IndexWriter iw = new IndexWriter(dir, iwc))
        {
            float[][] values = new float[][]
            {
                new float[]
                {
                    0,
                    1,
                    2
                }
            };
            if (similarityFunction == VectorSimilarityFunction.DotProduct)
            {
                VectorUtil.L2normalize(values[0]);
            }

            if (vectorEncoding == VectorEncoding.Byte)
            {
                for (int i = 0; i < 3; i++)
                {
                    values[0][i] = (float)Math.Floor(values[0][i] * 127);
                }
            }

            Add(iw, 0, values[0]);
            AssertConsistentGraph(iw, values);
            iw.Commit();
            AssertConsistentGraph(iw, values);
        }
    }

    /// <summary>
    /// Verify that the graph properties are preserved when merging
    /// </summary>
    public virtual void TestMerge()
    {
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = codec;
        using (Directory dir = NewDirectory())
        using (IndexWriter iw = new IndexWriter(dir, iwc))
        {
            int numDoc = AtLeast(100);
            int dimension = AtLeast(10);
            float[][] values = RandomVectors(numDoc, dimension);
            for (int i = 0; i < numDoc; i++)
            {
                if (Random().NextBoolean())
                {
                    values[i] = RandomVector(dimension);
                }

                Add(iw, i, values[i]);
                if (Random().NextInt(10) == 3)
                {
                    iw.Commit();
                }
            }

            if (Random().NextBoolean())
            {
                iw.ForceMerge(1);
            }

            AssertConsistentGraph(iw, values);
        }
    }

    /// <summary>
    /// Test writing and reading of multiple vector fields *
    /// </summary>
    public virtual void TestMultipleVectorFields()
    {
        int numVectorFields = RandomIntBetween(2, 5);
        int numDoc = AtLeast(100);
        int[] dims = new int[numVectorFields];
        float[][][] values = new float[numVectorFields][][];
        FieldType[] fieldTypes = new FieldType[numVectorFields];
        for (int field = 0; field < numVectorFields; field++)
        {
            dims[field] = AtLeast(3);
            values[field] = RandomVectors(numDoc, dims[field]);
            fieldTypes[field] = KnnFloatVectorField.CreateFieldType(dims[field], similarityFunction);
        }

        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.Codec = codec;
        using (Directory dir = NewDirectory())
        using (IndexWriter iw = new IndexWriter(dir, iwc))
        {
            for (int docID = 0; docID < numDoc; docID++)
            {
                Document doc = new Document();
                for (int field = 0; field < numVectorFields; field++)
                {
                    float[] vector = values[field][docID];
                    if (vector != null)
                    {
                        doc.Add(new KnnFloatVectorField(KnnGraphField + field, vector, fieldTypes[field]));
                    }
                }

                string idString = Convert.ToString(docID);
                doc.Add(new StringField("id", idString, Field.Store.Yes));
                iw.AddDocument(doc);
            }

            for (int field = 0; field < numVectorFields; field++)
            {
                AssertConsistentGraph(iw, values[field], KnnGraphField + field);
            }
        }
    }

    private float[][] RandomVectors(int numDoc, int dimension)
    {
        float[][] values = new float[numDoc][];
        for (int i = 0; i < numDoc; i++)
        {
            if (Random().NextBoolean())
            {
                values[i] = RandomVector(dimension);
            }
        }

        return values;
    }

    private float[] RandomVector(int dimension)
    {
        float[] value = new float[dimension];
        for (int j = 0; j < dimension; j++)
        {
            value[j] = Random().NextFloat();
        }

        VectorUtil.L2normalize(value);
        if (vectorEncoding == VectorEncoding.Byte)
        {
            for (int j = 0; j < dimension; j++)
            {
                value[j] = (byte)(int)(value[j] * 127);
            }
        }

        return value;
    }

    /// <summary>
    /// Verify that searching does something reasonable
    /// </summary>
    public virtual void TestSearch()
    {
        // We can't use dot product here since the vectors are laid out on a grid, not a sphere.
        similarityFunction = VectorSimilarityFunction.Euclidean;
        IndexWriterConfig config = NewIndexWriterConfig();
        config.Codec = float32Codec;
        using (Directory dir = NewDirectory())
        using (IndexWriter iw = new IndexWriter(dir, config))
        {
            IndexData(iw);
            using (DirectoryReader dr = DirectoryReader.Open(iw))
            {
                // results are ordered by score (descending) and docid (ascending);
                // This is the insertion order:
                // column major, origin at upper left
                //  0 15  5 20 10
                //  3 18  8 23 13
                //  6 21 11  1 16
                //  9 24 14  4 19
                // 12  2 17  7 22
                /* For this small graph the "search" is exhaustive, so this mostly tests the APIs, the
                 * orientation of the various priority queues, the scoring function, but not so much the
                 * approximate KNN search algorithm
                 */
                AssertGraphSearch(new int[] { 0, 15, 3, 18, 5 }, new float[] { 0.99F, 0.55F, 0.50F, 0.36F, 0.22F }, new float[] { 0F, 0.1F }, dr);
                // Tiebreaking by docid must be done after search.
                // assertGraphSearch(new int[]{11, 1, 8, 14, 21}, new float[]{2, 2}, dr);
                AssertGraphSearch(new int[] { 15, 18, 0, 3, 5 }, new float[] { 0.88F, 0.65F, 0.58F, 0.47F, 0.40F }, new float[] { 0.3F, 0.8F }, dr);
            }
        }
    }

    private void IndexData(IndexWriter iw)
    {
        // Add a document for every cartesian point in an NxN square so we can
        // easily know which are the nearest neighbors to every point. Insert by iterating
        // using a prime number that is not a divisor of N*N so that we will hit each point once,
        // and chosen so that points will be inserted in a deterministic
        // but somewhat distributed pattern
        int n = 5, stepSize = 17;
        float[][] values = new float[n * n][];
        int index = 0;
        for (int i = 0; i < values.Length; i++)
        {
            // System.out.printf("%d: (%d, %d)\n", i, index % n, index / n);
            int x = index % n, y = index / n;
            values[i] = new float[]
            {
                x,
                y
            };
            index = (index + stepSize) % (n * n);
            Add(iw, i, values[i]);
            if (i == 13)
            {
                // create 2 segments
                iw.Commit();
            }
        }

        bool forceMerge = Random().NextBoolean();
        if (forceMerge)
        {
            iw.ForceMerge(1);
        }

        AssertConsistentGraph(iw, values);
    }

    public virtual void TestMultiThreadedSearch()
    {
        similarityFunction = VectorSimilarityFunction.Euclidean;
        IndexWriterConfig config = NewIndexWriterConfig();
        config.Codec = float32Codec;
        Directory dir = NewDirectory();
        IndexWriter iw = new IndexWriter(dir, config);
        IndexData(iw);
        SearcherManager manager = new SearcherManager(iw, new SearcherFactory());
        ThreadWrapper[] threads = new ThreadWrapper[RandomIntBetween(2, 5)];
        CountDownLatch latch = new CountDownLatch(1);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new ThreadWrapper(() =>
            {
                try
                {
                    latch.Await();
                    IndexSearcher searcher = manager.Acquire();
                    try
                    {
                        AssertGraphSearch(new int[] { 0, 15, 3, 18, 5 }, new float[] { 0.99F, 0.55F, 0.50F, 0.36F, 0.22F }, new float[] { 0F, 0.1F }, searcher.IndexReader);
                    }
                    finally
                    {
                        manager.Release(searcher);
                    }
                }
                catch (Exception e)
                {
                    throw new Exception(nameof(Exception), e);
                }
            });
            threads[i].Start();
        }

        latch.CountDown();
        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        IOUtils.Dispose(manager, iw, dir);
    }

    private void AssertGraphSearch(int[] expected, float[] expectedScores, float[] vector, IndexReader reader)
    {
        TopDocs results = DoKnnSearch(reader, vector, 5);
        StoredFields storedFields = reader.GetStoredFields();
        foreach (ScoreDoc doc in results.ScoreDocs)
        {
            // map docId to insertion id
            doc.Doc = int.Parse(storedFields.GetDocument(doc.Doc)["id"]);
        }

        AssertResults(expected, expectedScores, results);
    }

    private static TopDocs DoKnnSearch(IndexReader reader, float[] vector, int k)
    {
        IndexSearcher searcher = new IndexSearcher(reader);
        return searcher.Search(new KnnFloatVectorQuery(KnnGraphField, vector, k), k);
    }

    private void AssertResults(int[] expected, float[] expectedScores, TopDocs results)
    {
        AssertEquals(results.ToString(), expected.Length, results.ScoreDocs.Length);
        for (int i = expected.Length - 1; i >= 0; i--)
        {
            AssertEquals("doc mismatch at idx: " + i + " results: " + Arrays.ToString(results.ScoreDocs), expected[i], results.ScoreDocs[i].Doc);
            AssertEquals("score mismatch at idx: " + i + " results: " + Arrays.ToString(results.ScoreDocs), expectedScores[i], results.ScoreDocs[i].Score, 0.01F);
        }
    }

    private void AssertConsistentGraph(IndexWriter iw, float[][] values)
    {
        AssertConsistentGraph(iw, values, KnnGraphField);
    }

    // For each leaf, verify that its graph nodes are 1-1 with vectors, that the vectors are the
    // expected values, and that the graph is fully connected and symmetric.
    // NOTE: when we impose max-fanout on the graph it wil no longer be symmetric, but should still
    // be fully connected. Is there any other invariant we can test? Well, we can check that max
    // fanout is respected. We can test *desirable* properties of the graph like small-world
    // (the graph diameter should be tightly bounded).
    private void AssertConsistentGraph(IndexWriter iw, float[][] values, string vectorField)
    {
        int numDocsWithVectors = 0;
        using (DirectoryReader dr = DirectoryReader.Open(iw))
        {
            foreach (LeafReaderContext ctx in dr.Leaves)
            {
                LeafReader reader = ctx.Reader;
                KnnVectorsReader knnFieldReader = ((CodecReader)reader).VectorReader;
                if (knnFieldReader == null)
                {
                    continue;
                }

                KnnVectorsReader vectorReader = knnFieldReader.UnwrapReaderForField(vectorField);
                if (!(vectorReader is IHnswGraphProvider graphProvider))
                {
                    continue;
                }

                HnswGraph graphValues = graphProvider.GetGraph(vectorField);
                FloatVectorValues vectorValues = reader.GetFloatVectorValues(vectorField);
                if (vectorValues == null)
                {
                    if (Asserts.Enabled && !(graphValues == null))
                        throw new InvalidOperationException("graphValues==null");
                    continue;
                }

                // assert vector values:
                // stored vector values are the same as original
                int nextDocWithVectors = 0;
                StoredFields storedFields = reader.GetStoredFields();
                KnnVectorValues.DocIndexIterator iterator = vectorValues.GetIterator();
                for (int i = 0; i < reader.MaxDoc; i++)
                {
                    nextDocWithVectors = iterator.Advance(i);
                    while (i < nextDocWithVectors && i < reader.MaxDoc)
                    {
                        int subid = int.Parse(storedFields.GetDocument(i)["id"]);
                        AssertNull("document " + subid + ", expected to have no vector, does have one", values[subid]);
                        ++i;
                    }

                    if (nextDocWithVectors == NoMoreDocs)
                    {
                        break;
                    }

                    int id = int.Parse(storedFields.GetDocument(i)["id"]);
                    // documents with KnnGraphValues have the expected vectors
                    float[] scratch = vectorValues.GetVectorValue(iterator.Index);
                    AssertArrayEquals("vector did not match for doc " + i + ", id=" + id + ": " + Arrays.ToString(scratch), values[id], scratch, 0);
                    numDocsWithVectors++;
                }

                // if IndexDisi.doc == NoMoreDocs, we should not call IndexDisi.nextDoc()
                if (nextDocWithVectors != NoMoreDocs)
                {
                    AssertEquals(NoMoreDocs, iterator.NextDoc());
                }
                else
                {
                    AssertEquals(NoMoreDocs, iterator.DocID);
                }

                // assert graph values:
                // For each level of the graph assert that:
                // 1. There are no orphan nodes without any friends
                // 2. If orphans are found, than the level must contain only 0 or a single node
                // 3. If the number of nodes on the level doesn't exceed maxConnOnLevel, assert that the
                // graph is
                //   fully connected, i.e. any node is reachable from any other node.
                // 4. If the number of nodes on the level exceeds maxConnOnLevel, assert that maxConnOnLevel
                // is respected.
                for (int level = 0; level < graphValues.NumLevels; level++)
                {
                    int maxConnOnLevel = level == 0 ? M * 2 : M;
                    int[][] graphOnLevel = new int[graphValues.Count][];
                    int countOnLevel = 0;
                    bool foundOrphan = false;
                    HnswGraph.NodesIterator nodesItr = graphValues.GetNodesOnLevel(level);
                    while (nodesItr.HasNext())
                    {
                        int node = nodesItr.NextInt();
                        graphValues.Seek(level, node);
                        int arc;
                        IList<int> friends = new List<int>();
                        while ((arc = graphValues.NextNeighbor()) != NoMoreDocs)
                        {
                            friends.Add(arc);
                        }

                        if (friends.Count == 0)
                        {
                            foundOrphan = true;
                        }
                        else
                        {
                            int[] friendsCopy = new int[friends.Count];
                            Arrays.SetAll(friendsCopy, (i) => friends[i]);
                            graphOnLevel[node] = friendsCopy;
                        }

                        countOnLevel++;
                    }

                    AssertEquals(nodesItr.Count, countOnLevel);
                    AssertFalse("No nodes on level [" + level + "]", countOnLevel == 0);
                    if (countOnLevel == 1)
                    {
                        AssertTrue("Graph with 1 node has unexpected neighbors on level [" + level + "]", foundOrphan);
                    }
                    else
                    {
                        AssertFalse("Graph has orphan nodes with no friends on level [" + level + "]", foundOrphan);
                        if (maxConnOnLevel > countOnLevel)
                        {
                            // assert that the graph is fully connected,
                            // i.e. any node can be reached from any other node
                            AssertConnected(graphOnLevel);
                        }
                        else
                        {
                            // assert that max-connections was respected
                            AssertMaxConn(graphOnLevel, maxConnOnLevel);
                        }
                    }
                }
            }
        }

        int expectedNumDocsWithVectors = 0;
        foreach (float[] value in values)
        {
            if (value != null)
            {
                ++expectedNumDocsWithVectors;
            }
        }

        AssertEquals(expectedNumDocsWithVectors, numDocsWithVectors);
    }

    public static void AssertMaxConn(int[][] graph, int maxConn)
    {
        foreach (int[] ints in graph)
        {
            if (ints != null)
            {
                if (Asserts.Enabled && !(ints.Length <= maxConn))
                    throw new InvalidOperationException("(ints.length<=maxConn)");
                foreach (int k in ints)
                {
                    AssertNotNull(graph[k]);
                }
            }
        }
    }

    /// <summary>
    /// Assert that every node is reachable from some other node
    /// </summary>
    private static void AssertConnected(int[][] graph)
    {
        IList<int> nodes = new List<int>();
        HashSet<int> visited = new HashSet<int>();
        IList<int> queue = new List<int>();
        for (int i = 0; i < graph.Length; i++)
        {
            if (graph[i] != null)
            {
                nodes.Add(i);
            }
        }

        // start from any node
        int startIdx = Random().NextInt(nodes.Count);
        queue.Add(nodes[startIdx]);
        while (queue.IsEmpty() == false)
        {
            int i = queue.GetFirst();
            queue.RemoveFirst();
            AssertNotNull("expected neighbors of " + i, graph[i]);
            visited.Add(i);
            foreach (int j in graph[i])
            {
                if (visited.Contains(j) == false)
                {
                    queue.Add(j);
                }
            }
        }

        // assert that every node is reachable from some other node as it was visited
        foreach (int node in nodes)
        {
            AssertTrue("Attempted to walk entire graph but never visited node [" + node + "]", visited.Contains(node));
        }
    }

    private void Add(IndexWriter iw, int id, float[] vector)
    {
        Add(iw, id, vector, similarityFunction);
    }

    private void Add(IndexWriter iw, int id, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        Document doc = new Document();
        if (vector != null)
        {
            FieldType fieldType = KnnFloatVectorField.CreateFieldType(vector.Length, similarityFunction);
            doc.Add(new KnnFloatVectorField(KnnGraphField, vector, fieldType));
        }

        string idString = Convert.ToString(id);
        doc.Add(new StringField("id", idString, Field.Store.Yes));
        doc.Add(new SortedDocValuesField("id", new BytesRef(idString)));
        iw.UpdateDocument(new Term("id", idString), doc);
    }
}
