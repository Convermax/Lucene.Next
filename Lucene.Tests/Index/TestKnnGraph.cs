using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.Hnsw.HnswGraphBuilder;
using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene104;
using Lucene.Codecs.Lucene99;
using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Hnsw;
using static Lucene.Util.Hnsw.HnswGraph;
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
using static System.RandomizedTest;

namespace Lucene.Index;
public class TestKnnGraph : LuceneTestCase
{
    private static readonly string KNN_GRAPH_FIELD = "vector";
    private static int M = HnswGraphBuilder.DEFAULT_MAX_CONN;
    private Codec codec;
    private Codec float32Codec;
    private VectorEncoding vectorEncoding;
    private VectorSimilarityFunction similarityFunction;
    public override void SetUp()
    {
        base.SetUp();
        randSeed = Random().NextLong();
        if (Random().NextBoolean())
        {
            M = Random().NextInt(256) + 3;
        }

        int similarity = Random().NextInt(Enum.GetValues<VectorSimilarityFunction>().Length - 1) + 1;
        similarityFunction = Enum.GetValues<VectorSimilarityFunction>()[similarity];
        vectorEncoding = RandomVectorEncoding();
        bool quantized = RandomBoolean();
        codec = TestUtil.AlwaysKnnVectorsFormat(quantized ? new Lucene104HnswScalarQuantizedVectorsFormat(M, HnswGraphBuilder.DEFAULT_BEAM_WIDTH) : new Lucene99HnswVectorsFormat(M, HnswGraphBuilder.DEFAULT_BEAM_WIDTH));
        float32Codec = TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(M, HnswGraphBuilder.DEFAULT_BEAM_WIDTH));
    }

    private VectorEncoding RandomVectorEncoding()
    {
        return Enum.GetValues<VectorEncoding>()[Random().NextInt(Enum.GetValues<VectorEncoding>().Length)];
    }
    public override void Dispose()
    {
        base.Dispose();
        M = HnswGraphBuilder.DEFAULT_MAX_CONN;
    }

    /// <summary>
    /// Basic test of creating documents in a graph
    /// </summary>
    public virtual void TestBasic()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(codec)))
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
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(codec)))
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
            if (similarityFunction == VectorSimilarityFunction.DOT_PRODUCT)
            {
                VectorUtil.L2normalize(values[0]);
            }

            if (vectorEncoding == VectorEncoding.BYTE)
            {
                for (int i = 0; i < 3; i++)
                {
                    values[0][i] = (float)(Math.Floor(values[0][i] * 127));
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
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(codec)))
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

        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetCodec(codec)))
        {
            for (int docID = 0; docID < numDoc; docID++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                for (int field = 0; field < numVectorFields; field++)
                {
                    float[] vector = values[field][docID];
                    if (vector != null)
                    {
                        doc.Add(new KnnFloatVectorField(KNN_GRAPH_FIELD + field, vector, fieldTypes[field]));
                    }
                }

                string idString = Convert.ToString(docID);
                doc.Add(new StringField("id", idString, Field.Store.YES));
                iw.AddDocument(doc);
            }

            for (int field = 0; field < numVectorFields; field++)
            {
                AssertConsistentGraph(iw, values[field], KNN_GRAPH_FIELD + field);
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
        if (vectorEncoding == VectorEncoding.BYTE)
        {
            for (int j = 0; j < dimension; j++)
            {
                value[j] = (byte)(int)((value[j] * 127));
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
        similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetCodec(float32Codec);
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config))
        {
            IndexData(iw);
            using (Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw))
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

    private void IndexData(Lucene.Index.IndexWriter iw)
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
        similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetCodec(float32Codec);
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, config);
        IndexData(iw);
        SearcherManager manager = new SearcherManager(iw, new SearcherFactory());
        ThreadWrapper[] threads = new ThreadWrapper[RandomIntBetween(2, 5)];
        CountDownLatch latch = new CountDownLatch(1);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new ThreadWrapper((() =>
            {
                try
                {
                    latch.Await();
                    IndexSearcher searcher = manager.Acquire();
                    try
                    {
                        AssertGraphSearch(new int[] { 0, 15, 3, 18, 5 }, new float[] { 0.99F, 0.55F, 0.50F, 0.36F, 0.22F }, new float[] { 0F, 0.1F }, searcher.GetIndexReader());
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
            }));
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
        StoredFields storedFields = reader.StoredFields();
        foreach (ScoreDoc doc in results.scoreDocs)
        {
            // map docId to insertion id
            doc.doc = int.Parse(storedFields.Document(doc.doc)["id"]);
        }

        AssertResults(expected, expectedScores, results);
    }

    private static TopDocs DoKnnSearch(IndexReader reader, float[] vector, int k)
    {
        IndexSearcher searcher = new IndexSearcher(reader);
        return searcher.Search(new KnnFloatVectorQuery(KNN_GRAPH_FIELD, vector, k), k);
    }

    private void AssertResults(int[] expected, float[] expectedScores, TopDocs results)
    {
        AssertEquals(results.ToString(), expected.Length, results.scoreDocs.Length);
        for (int i = expected.Length - 1; i >= 0; i--)
        {
            AssertEquals("doc mismatch at idx: " + i + " results: " + DummyArrays.ToString(results.scoreDocs), expected[i], results.scoreDocs[i].doc);
            AssertEquals("score mismatch at idx: " + i + " results: " + DummyArrays.ToString(results.scoreDocs), expectedScores[i], results.scoreDocs[i].score, 0.01F);
        }
    }

    private void AssertConsistentGraph(Lucene.Index.IndexWriter iw, float[][] values)
    {
        AssertConsistentGraph(iw, values, KNN_GRAPH_FIELD);
    }

    // For each leaf, verify that its graph nodes are 1-1 with vectors, that the vectors are the
    // expected values, and that the graph is fully connected and symmetric.
    // NOTE: when we impose max-fanout on the graph it wil no longer be symmetric, but should still
    // be fully connected. Is there any other invariant we can test? Well, we can check that max
    // fanout is respected. We can test *desirable* properties of the graph like small-world
    // (the graph diameter should be tightly bounded).
    private void AssertConsistentGraph(Lucene.Index.IndexWriter iw, float[][] values, string vectorField)
    {
        int numDocsWithVectors = 0;
        using (Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw))
        {
            foreach (LeafReaderContext ctx in dr.Leaves())
            {
                LeafReader reader = ctx.Reader();
                KnnVectorsReader knnFieldReader = ((CodecReader)(reader)).GetVectorReader();
                if (knnFieldReader == null)
                {
                    continue;
                }

                KnnVectorsReader vectorReader = knnFieldReader.UnwrapReaderForField(vectorField);
                if (!(vectorReader is HnswGraphProvider graphProvider))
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
                StoredFields storedFields = reader.StoredFields();
                KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
                for (int i = 0; i < reader.MaxDoc(); i++)
                {
                    nextDocWithVectors = iterator.Advance(i);
                    while (i < nextDocWithVectors && i < reader.MaxDoc())
                    {
                        int subid = int.Parse(storedFields.Document(i)["id"]);
                        AssertNull("document " + subid + ", expected to have no vector, does have one", values[subid]);
                        ++i;
                    }

                    if (nextDocWithVectors == NO_MORE_DOCS)
                    {
                        break;
                    }

                    int id = int.Parse(storedFields.Document(i)["id"]);
                    // documents with KnnGraphValues have the expected vectors
                    float[] scratch = vectorValues.VectorValue(iterator.Index());
                    AssertArrayEquals("vector did not match for doc " + i + ", id=" + id + ": " + DummyArrays.ToString(scratch), values[id], scratch, 0);
                    numDocsWithVectors++;
                }

                // if IndexDisi.doc == NO_MORE_DOCS, we should not call IndexDisi.nextDoc()
                if (nextDocWithVectors != NO_MORE_DOCS)
                {
                    AssertEquals(NO_MORE_DOCS, iterator.NextDoc());
                }
                else
                {
                    AssertEquals(NO_MORE_DOCS, iterator.DocID());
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
                for (int level = 0; level < graphValues.NumLevels(); level++)
                {
                    int maxConnOnLevel = level == 0 ? M * 2 : M;
                    int[][] graphOnLevel = new int[graphValues.Size()][];
                    int countOnLevel = 0;
                    bool foundOrphan = false;
                    Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesItr = graphValues.GetNodesOnLevel(level);
                    while (nodesItr.HasNext())
                    {
                        int node = nodesItr.NextInt();
                        graphValues.Seek(level, node);
                        int arc;
                        IList<int> friends = new List<int>();
                        while ((arc = graphValues.NextNeighbor()) != NO_MORE_DOCS)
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
                            DummyArrays.SetAll(friendsCopy,(i) => friends[i]);
                            graphOnLevel[node] = friendsCopy;
                        }

                        countOnLevel++;
                    }

                    AssertEquals(nodesItr.Size(), countOnLevel);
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
                if (Asserts.Enabled && !((ints.Length <= maxConn)))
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

    private void Add(Lucene.Index.IndexWriter iw, int id, float[] vector)
    {
        Add(iw, id, vector, similarityFunction);
    }

    private void Add(Lucene.Index.IndexWriter iw, int id, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        Lucene.Document.Document doc = new Lucene.Document.Document();
        if (vector != null)
        {
            FieldType fieldType = KnnFloatVectorField.CreateFieldType(vector.Length, similarityFunction);
            doc.Add(new KnnFloatVectorField(KNN_GRAPH_FIELD, vector, fieldType));
        }

        string idString = Convert.ToString(id);
        doc.Add(new StringField("id", idString, Field.Store.YES));
        doc.Add(new SortedDocValuesField("id", new BytesRef(idString)));
        iw.UpdateDocument(new Term("id", idString), doc);
    }
}
