using static Org.Apache.Lucene.Search.DocIdSetIterator;
using static Org.Apache.Lucene.Util.Hnsw.HnswGraphBuilder;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Lucene99;
using Org.Apache.Lucene.Codecs.Perfield;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
using static Org.Apache.Lucene.Util.Hnsw.HnswGraph;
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

namespace Org.Apache.Lucene.Index;
public class TestKnnGraph : LuceneTestCase
{
    private static readonly string KNN_GRAPH_FIELD = "vector";
    private static int M = HnswGraphBuilder.DEFAULT_MAX_CONN;
    private Codec codec;
    private Codec float32Codec;
    private VectorEncoding vectorEncoding;
    private VectorSimilarityFunction similarityFunction;
    public virtual void Setup()
    {
        randSeed = Random().NextLong();
        if (Random().NextBoolean())
        {
            M = Random().NextInt(256) + 3;
        }

        int similarity = Random().NextInt(VectorSimilarityFunction.Values().length - 1) + 1;
        similarityFunction = VectorSimilarityFunction.Values()[similarity];
        vectorEncoding = RandomVectorEncoding();
        bool quantized = RandomBoolean();
        codec = new AnonymousFilterCodec(TestUtil.GetDefaultCodec().GetName(), TestUtil.GetDefaultCodec());
        float32Codec = new AnonymousFilterCodec1(TestUtil.GetDefaultCodec().GetName(), TestUtil.GetDefaultCodec());
    }

    private sealed class AnonymousPerFieldKnnVectorsFormat : PerFieldKnnVectorsFormat
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return quantized ? new Lucene99HnswScalarQuantizedVectorsFormat(M, HnswGraphBuilder.DEFAULT_BEAM_WIDTH) : new Lucene99HnswVectorsFormat(M, HnswGraphBuilder.DEFAULT_BEAM_WIDTH);
        }
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return new AnonymousPerFieldKnnVectorsFormat();
        }
    }

    private sealed class AnonymousPerFieldKnnVectorsFormat1 : PerFieldKnnVectorsFormat
    {
        public override KnnVectorsFormat GetKnnVectorsFormatForField(string field)
        {
            return new Lucene99HnswVectorsFormat(M, HnswGraphBuilder.DEFAULT_BEAM_WIDTH);
        }
    }

    private sealed class AnonymousFilterCodec1 : FilterCodec
    {
        public override KnnVectorsFormat KnnVectorsFormat()
        {
            return new AnonymousPerFieldKnnVectorsFormat1();
        }
    }

    private VectorEncoding RandomVectorEncoding()
    {
        return VectorEncoding.Values()[Random().NextInt(VectorEncoding.Values().length)];
    }

    public virtual void Cleanup()
    {
        M = HnswGraphBuilder.DEFAULT_MAX_CONN;
    }

    /// <summary>
    /// Basic test of creating documents in a graph
    /// </summary>
    public virtual void TestBasic()
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null).SetCodec(codec)))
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
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null).SetCodec(codec)))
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
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null).SetCodec(codec)))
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

        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(null).SetCodec(codec)))
        {
            for (int docID = 0; docID < numDoc; docID++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
                value[j] = (byte)((value[j] * 127));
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
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetCodec(float32Codec);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, config))
        {
            IndexData(iw);
            using (Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw))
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
                AssertGraphSearch(new int[] { 0, 15, 3, 18, 5 }, new float[] { 0F, 0.1F }, dr);
                // Tiebreaking by docid must be done after search.
                // assertGraphSearch(new int[]{11, 1, 8, 14, 21}, new float[]{2, 2}, dr);
                AssertGraphSearch(new int[] { 15, 18, 0, 3, 5 }, new float[] { 0.3F, 0.8F }, dr);
            }
        }
    }

    private void IndexData(Org.Apache.Lucene.Index.IndexWriter iw)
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
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig();
        config.SetCodec(float32Codec);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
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
                        KnnFloatVectorQuery query = new KnnFloatVectorQuery("vector", new float[] { 0F, 0.1F }, 5);
                        TopDocs results = searcher.Search(query, 5);
                        StoredFields storedFields = searcher.StoredFields();
                        foreach (ScoreDoc doc in results.scoreDocs)
                        {
                            // map docId to insertion id
                            doc.doc = int.Parse(storedFields.Document(doc.doc)["id"]);
                        }

                        AssertResults(new int[] { 0, 15, 3, 18, 5 }, results);
                    }
                    finally
                    {
                        manager.Release(searcher);
                    }
                }
                catch (Exception e)
                {
                    throw new Exception(e);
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

    private void AssertGraphSearch(int[] expected, float[] vector, IndexReader reader)
    {
        TopDocs results = DoKnnSearch(reader, vector, 5);
        StoredFields storedFields = reader.StoredFields();
        foreach (ScoreDoc doc in results.scoreDocs)
        {
            // map docId to insertion id
            doc.doc = int.Parse(storedFields.Document(doc.doc)["id"]);
        }

        AssertResults(expected, results);
    }

    private static TopDocs DoKnnSearch(IndexReader reader, float[] vector, int k)
    {
        TopDocs[] results = new TopDocs[reader.Leaves().Count];
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            Bits liveDocs = ctx.Reader().GetLiveDocs();
            results[ctx.ord] = ctx.Reader().SearchNearestVectors(KNN_GRAPH_FIELD, vector, k, liveDocs, int.MaxValue);
            if (ctx.docBase > 0)
            {
                foreach (ScoreDoc doc in results[ctx.ord].scoreDocs)
                {
                    doc.doc += ctx.docBase;
                }
            }
        }

        return TopDocs.Merge(k, results);
    }

    private void AssertResults(int[] expected, TopDocs results)
    {
        AssertEquals(results.ToString(), expected.Length, results.scoreDocs.Length);
        for (int i = expected.Length - 1; i >= 0; i--)
        {
            AssertEquals(Arrays.ToString(results.scoreDocs), expected[i], results.scoreDocs[i].doc);
        }
    }

    private void AssertConsistentGraph(Org.Apache.Lucene.Index.IndexWriter iw, float[][] values)
    {
        AssertConsistentGraph(iw, values, KNN_GRAPH_FIELD);
    }

    // For each leaf, verify that its graph nodes are 1-1 with vectors, that the vectors are the
    // expected values, and that the graph is fully connected and symmetric.
    // NOTE: when we impose max-fanout on the graph it wil no longer be symmetric, but should still
    // be fully connected. Is there any other invariant we can test? Well, we can check that max
    // fanout is respected. We can test *desirable* properties of the graph like small-world
    // (the graph diameter should be tightly bounded).
    private void AssertConsistentGraph(Org.Apache.Lucene.Index.IndexWriter iw, float[][] values, string vectorField)
    {
        int numDocsWithVectors = 0;
        using (Org.Apache.Lucene.Index.DirectoryReader dr = DirectoryReader.Open(iw))
        {
            foreach (LeafReaderContext ctx in dr.Leaves())
            {
                LeafReader reader = ctx.Reader();
                PerFieldKnnVectorsFormat.FieldsReader perFieldReader = (PerFieldKnnVectorsFormat.FieldsReader)(((CodecReader)(reader)).GetVectorReader());
                if (perFieldReader == null)
                {
                    continue;
                }

                Lucene99HnswVectorsReader vectorReader = (Lucene99HnswVectorsReader)(perFieldReader.GetFieldReader(vectorField));
                if (vectorReader == null)
                {
                    continue;
                }

                HnswGraph graphValues = vectorReader.GetGraph(vectorField);
                FloatVectorValues vectorValues = reader.GetFloatVectorValues(vectorField);
                if (vectorValues == null)
                {
                    if (!(graphValues == null))
                        Debug.Fail("graphValues==null");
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
                        int id = int.Parse(storedFields.Document(i)["id"]);
                        AssertNull("document " + id + ", expected to have no vector, does have one", values[id]);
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
                    int[][] graphOnLevel = new int[graphValues.Count()][];
                    int countOnLevel = 0;
                    bool foundOrphan = false;
                    Org.Apache.Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesItr = graphValues.GetNodesOnLevel(level);
                    while (nodesItr.HasNext())
                    {
                        int node = nodesItr.NextInt();
                        graphValues.Seek(level, node);
                        int arc;
                        IList<int> friends = new List();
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
                            DummyArrays.SetAll(friendsCopy, friends.Get());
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
                if (!((ints.Length <= maxConn)))
                    Debug.Fail("(ints.length<=maxConn)");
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
        IList<int> nodes = new List();
        HashSet<int> visited = new HashSet();
        IList<int> queue = new LinkedList();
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
            int i = queue.Remove(0);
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

    private void Add(Org.Apache.Lucene.Index.IndexWriter iw, int id, float[] vector)
    {
        Add(iw, id, vector, similarityFunction);
    }

    private void Add(Org.Apache.Lucene.Index.IndexWriter iw, int id, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        if (vector != null)
        {
            FieldType fieldType = KnnFloatVectorField.CreateFieldType(vector.Length, similarityFunction);
            doc.Add(new KnnFloatVectorField(KNN_GRAPH_FIELD, vector, fieldType));
        }

        string idString = Convert.ToString(id);
        doc.Add(new StringField("id", idString, Field.Store.YES));
        doc.Add(new SortedDocValuesField("id", new BytesRef(idString)));
        // XSSystem.out.println("add " + idString + " " + DummyArrays.toString(vector));
        iw.UpdateDocument(new Term("id", idString), doc);
    }
}
