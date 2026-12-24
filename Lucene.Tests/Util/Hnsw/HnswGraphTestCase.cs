using System.Text;
using J2N;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Document;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Search.Knn;
using Lucene.Tests.Util;
using static Lucene.Index.VectorEncoding;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Tests.Util.RamUsageTester;

namespace Lucene.Util.Hnsw;

public abstract class HnswGraphTestCase<T> : LuceneTestCase
{
    internal VectorSimilarityFunction similarityFunction;
    internal DefaultFlatVectorScorer flatVectorScorer = DefaultFlatVectorScorer.INSTANCE;
    internal abstract VectorEncoding GetVectorEncoding();
    internal abstract Query KnnQuery(string field, T vector, int k);
    internal abstract T RandomVector(int dim);
    internal abstract KnnVectorValues VectorValues(int size, int dimension);
    internal abstract KnnVectorValues VectorValues(float[][] values);
    internal abstract KnnVectorValues VectorValues(LeafReader reader, string fieldName);
    internal abstract KnnVectorValues VectorValues(int size, int dimension, KnnVectorValues pregeneratedVectorValues, int pregeneratedOffset);
    internal abstract Lucene.Document.Field KnnVectorField(string name, T vector, VectorSimilarityFunction similarityFunction);
    internal abstract KnnVectorValues CircularVectorValues(int nDoc);
    internal abstract T GetTargetVector();
    protected virtual RandomVectorScorerSupplier BuildScorerSupplier(KnnVectorValues vectors)
    {
        return flatVectorScorer.GetRandomVectorScorerSupplier(similarityFunction, vectors);
    }

    protected virtual RandomVectorScorer BuildScorer(KnnVectorValues vectors, T query)
    {
        KnnVectorValues vectorsCopy = vectors.Copy();
        return GetVectorEncoding() switch
        {
            BYTE => flatVectorScorer.GetRandomVectorScorer(similarityFunction, vectorsCopy, (byte[])(object)(query)),
            FLOAT16 => flatVectorScorer.GetRandomVectorScorer(similarityFunction, vectorsCopy, (short[])(object)query),
            FLOAT32 => flatVectorScorer.GetRandomVectorScorer(similarityFunction, vectorsCopy, (float[])(object)(query))
        };
    }

    // Tests writing segments of various sizes and merging to ensure there are no errors
    // in the HNSW graph merging logic.
    public virtual void TestRandomReadWriteAndMerge()
    {
        int dim = Random().NextInt(100) + 1;
        int[] segmentSizes = new int[]
        {
            Random().NextInt(20) + 1,
            Random().NextInt(10) + 30,
            Random().NextInt(10) + 20
        };
        // Randomly delete vector documents
        bool[] addDeletes = new bool[]
        {
            Random().NextBoolean(),
            Random().NextBoolean(),
            Random().NextBoolean()
        };
        // randomly index other documents besides vector docs
        bool[] isSparse = new bool[]
        {
            Random().NextBoolean(),
            Random().NextBoolean(),
            Random().NextBoolean()
        };
        int numVectors = segmentSizes[0] + segmentSizes[1] + segmentSizes[2];
        int M = Random().NextInt(4) + 2;
        int beamWidth = Random().NextInt(10) + 5;
        long seed = Random().NextLong();
        KnnVectorValues vectors = VectorValues(numVectors, dim);
        HnswGraphBuilder.randSeed = seed;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(M, beamWidth))).SetMergePolicy(NewMergePolicy(Random()));
            using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < segmentSizes.Length; i++)
                {
                    int size = segmentSizes[i];
                    for (int ord = 0; ord < size; ord++)
                    {
                        if (isSparse[i] && Random().NextBoolean())
                        {
                            int d = Random().NextInt(10) + 1;
                            for (int j = 0; j < d; j++)
                            {
                                Lucene.Document.Document subdoc = new Lucene.Document.Document();
                                iw.AddDocument(subdoc);
                            }
                        }

                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        switch (vectors.GetEncoding())
                        {
                            case BYTE:
                                {
                                    doc.Add(KnnVectorField("field", (T)(object)(((ByteVectorValues)(vectors)).VectorValue(ord)), similarityFunction));
                                }

                                break;
                            case FLOAT16:
                                {
                                    doc.Add(KnnVectorField("field", (T)(object)((Float16VectorValues)vectors).VectorValue(ord), similarityFunction));
                                    break;
                                }

                            case FLOAT32:
                                {
                                    doc.Add(KnnVectorField("field", (T)(object)(((FloatVectorValues)(vectors)).VectorValue(ord)), similarityFunction));
                                    break;
                                }
                        }

                        doc.Add(new StringField("id", Convert.ToString(vectors.OrdToDoc(ord)), Field.Store.NO));
                        iw.AddDocument(doc);
                    }

                    iw.Commit();
                    if (addDeletes[i] && size > 1)
                    {
                        for (int d = 0; d < size; d += Random().NextInt(5) + 1)
                        {
                            iw.DeleteDocuments(new Term("id", Convert.ToString(d)));
                        }

                        iw.Commit();
                    }
                }

                iw.Commit();
                iw.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    KnnVectorValues values = VectorValues(ctx.Reader(), "field");
                    AssertEquals(dim, values.Dimension());
                }
            }
        }
    }

    public virtual void TestGraphMergeWithDeletes()
    {
        int M = 4;
        int beamWidth = 20;
        string vectorFieldName = "vec1";
        int numVectors = Random().NextInt(1000) + 1;
        int deletionProbaility = Random().NextInt(100);
        int dim = Random().NextInt(64) + 1;
        if (dim % 2 == 1)
        {
            dim++;
        }

        KnnVectorValues vectors = VectorValues(numVectors, dim);
        int deleteCount = 0;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(M, beamWidth, 0))).SetMergePolicy(NewMergePolicy(Random()));
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numVectors; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    switch (vectors.GetEncoding())
                    {
                        case BYTE:
                            {
                                doc.Add(KnnVectorField(vectorFieldName, (T)(object)(((ByteVectorValues)(vectors)).VectorValue(i)), similarityFunction));
                                break;
                            }

                        case FLOAT16:
                            {
                                doc.Add(KnnVectorField(vectorFieldName, (T)(object)((Float16VectorValues)vectors).VectorValue(i), similarityFunction));
                            }

                            break;
                        case FLOAT32:
                            {
                                doc.Add(KnnVectorField(vectorFieldName, (T)(object)(((FloatVectorValues)(vectors)).VectorValue(i)), similarityFunction));
                                break;
                            }
                    }

                    doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
                    w.AddDocument(doc);
                }

                w.Commit();
                for (int d = 0; d < numVectors; d++)
                {
                    if (Random().NextInt(100) < deletionProbaility)
                    {
                        deleteCount++;
                        w.DeleteDocuments(new Term("id", Convert.ToString(d)));
                    }
                }

                w.Commit();
                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    HnswGraph graphValues = ((Lucene99HnswVectorsReader)(((CodecReader)(ctx.Reader())).GetVectorReader().UnwrapReaderForField(vectorFieldName))).GetGraph(vectorFieldName);
                    AssertEquals(numVectors - deleteCount, graphValues.Size());
                }
            }
        }
    }

    private T VectorValue(KnnVectorValues vectors, int ord)
    {
        switch (vectors.GetEncoding())
        {
            case BYTE:
                {
                    return (T)(object)(((ByteVectorValues)(vectors)).VectorValue(ord));
                }

                break;
            case FLOAT16:
                {
                    return (T)(object)((Float16VectorValues)vectors).VectorValue(ord);
                }

            case FLOAT32:
                {
                    return (T)(object)(((FloatVectorValues)(vectors)).VectorValue(ord));
                }
        }

        throw new InvalidOperationException("unknown encoding " + vectors.GetEncoding());
    }

    // test writing out and reading in a graph gives the expected graph
    public virtual void TestReadWrite()
    {
        int dim = Random().NextInt(100) + 1;
        int nDoc = Random().NextInt(100) + 1;
        int M = Random().NextInt(4) + 2;
        int beamWidth = Random().NextInt(10) + 5;
        long seed = Random().NextLong();
        KnnVectorValues vectors = VectorValues(nDoc, dim);
        KnnVectorValues v2 = vectors.Copy(), v3 = vectors.Copy();
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, M, beamWidth, seed);
        HnswGraph hnsw = builder.Build(vectors.Size());
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => builder.AddGraphNode(0)));
        // Recreate the graph while indexing with the same random seed and write it out
        HnswGraphBuilder.randSeed = seed;
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int nVec = 0, indexedDoc = 0;
            // Don't merge randomly, create a single segment because we rely on the docid ordering for
            // this test
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(M, beamWidth, 0)));
            using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
            {
                KnnVectorValues.DocIndexIterator it2 = v2.GetEnumerator();
                while (it2.NextDoc() != NO_MORE_DOCS)
                {
                    while (indexedDoc < it2.DocID())
                    {
                        // increment docId in the index by adding empty documents
                        iw.AddDocument(new Lucene.Document.Document());
                        indexedDoc++;
                    }

                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(KnnVectorField("field", VectorValue(v2, it2.Index()), similarityFunction));
                    doc.Add(new StoredField("id", it2.DocID()));
                    iw.AddDocument(doc);
                    nVec++;
                    indexedDoc++;
                }
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    KnnVectorValues values = VectorValues(ctx.Reader(), "field");
                    AssertEquals(dim, values.Dimension());
                    AssertEquals(nVec, values.Size());
                    AssertEquals(indexedDoc, ctx.Reader().MaxDoc());
                    AssertEquals(indexedDoc, ctx.Reader().NumDocs());
                    AssertVectorsEqual(v3, values);
                    HnswGraph graphValues = ((Lucene99HnswVectorsReader)(((CodecReader)(ctx.Reader())).GetVectorReader().UnwrapReaderForField("field"))).GetGraph("field");
                    AssertGraphEqual(hnsw, graphValues);
                }
            }
        }
    }

    // test that sorted index returns the same search results as unsorted
    public virtual void TestSortedAndUnsortedIndicesReturnSameResults()
    {
        int dim = Random().NextInt(10) + 3;
        int nDoc = Random().NextInt(200) + 100;
        KnnVectorValues vectors = VectorValues(nDoc, dim);
        int M = Random().NextInt(10) + 5;
        int beamWidth = Random().NextInt(10) + 10;
        VectorSimilarityFunction similarityFunction = RandomizedTest.RandomFrom(Enum.GetValues<VectorSimilarityFunction>());
        long seed = Random().NextLong();
        HnswGraphBuilder.randSeed = seed;
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(M, beamWidth)));
        Lucene.Index.IndexWriterConfig iwc2 = new Lucene.Index.IndexWriterConfig().SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(M, beamWidth))).SetIndexSort(new Sort(new SortField("sortkey", SortField.Type.LONG)));
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Store.Directory dir2 = NewDirectory())
        {
            int indexedDoc = 0;
            using (Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, iwc))
            using (Lucene.Index.IndexWriter iw2 = new Lucene.Index.IndexWriter(dir2, iwc2))
            {
                for (int ord = 0; ord < vectors.Size(); ord++)
                {
                    while (indexedDoc < vectors.OrdToDoc(ord))
                    {
                        // increment docId in the index by adding empty documents
                        iw.AddDocument(new Lucene.Document.Document());
                        indexedDoc++;
                    }

                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(KnnVectorField("vector", VectorValue(vectors, ord), similarityFunction));
                    doc.Add(new StoredField("id", vectors.OrdToDoc(ord)));
                    doc.Add(new NumericDocValuesField("sortkey", Random().NextLong()));
                    iw.AddDocument(doc);
                    iw2.AddDocument(doc);
                    indexedDoc++;
                }
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            using (IndexReader reader2 = DirectoryReader.Open(dir2))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                IndexSearcher searcher2 = new IndexSearcher(reader2);
                for (int i = 0; i < 10; i++)
                {
                    // ask to explore a lot of candidates to ensure the same returned hits,
                    // as graphs of 2 indices are organized differently
                    Query query = KnnQuery("vector", RandomVector(dim), 60);
                    int searchSize = 5;
                    IList<string> ids1 = new List<string>(searchSize);
                    IList<int> docs1 = new List<int>(searchSize);
                    IList<string> ids2 = new List<string>(searchSize);
                    IList<int> docs2 = new List<int>(searchSize);
                    // Check if a duplicate score exists in n+1, if so, this test is invalid
                    // Else, continue to fail on ID equality as this test failed
                    TopDocs topDocs = searcher.Search(query, searchSize + 1);
                    float lastScore = -1;
                    StoredFields storedFields = reader.StoredFields();
                    for (int j = 0; j < searchSize + 1; j++)
                    {
                        ScoreDoc scoreDoc = topDocs.scoreDocs[j];
                        if (scoreDoc.score == lastScore)
                        {
                            // if we have repeated score this test is invalid
                            goto OUTER;
                        }
                        else
                        {
                            lastScore = scoreDoc.score;
                        }

                        if (j < searchSize)
                        {
                            Lucene.Document.Document doc = storedFields.Document(scoreDoc.doc, Set.Of("id"));
                            ids1.Add(doc["id"]);
                            docs1.Add(scoreDoc.doc);
                        }
                    }

                    TopDocs topDocs2 = searcher2.Search(query, searchSize);
                    StoredFields storedFields2 = reader2.StoredFields();
                    foreach (ScoreDoc scoreDoc in topDocs2.scoreDocs)
                    {
                        Lucene.Document.Document doc = storedFields2.Document(scoreDoc.doc, Set.Of("id"));
                        ids2.Add(doc["id"]);
                        docs2.Add(scoreDoc.doc);
                    }

                    AssertEquals(ids1, ids2);
                    // doc IDs are not equal, as in the second sorted index docs are organized differently
                    AssertNotEquals(docs1, docs2);
                OUTER:;
                }
            }
        }
    }

    internal virtual IList<int> SortedNodesOnLevel(HnswGraph h, int level)
    {
        Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesOnLevel = h.GetNodesOnLevel(level);
        IList<int> nodes = new List<int>();
        while (nodesOnLevel.HasNext())
        {
            nodes.Add(nodesOnLevel.Next());
        }

        Collections.Sort(nodes);
        return nodes;
    }

    internal virtual void AssertGraphEqual(HnswGraph g, HnswGraph h)
    {
        // construct these up front since they call seek which will mess up our test loop
        string prettyG = PrettyPrint(g);
        string prettyH = PrettyPrint(h);
        AssertEquals(String.Format(Locale.ROOT, "the number of levels in the graphs are different:\n{0}\n{1}", prettyG, prettyH), g.NumLevels(), h.NumLevels());
        AssertEquals(String.Format(Locale.ROOT, "the number of nodes in the graphs are different:\n{0}\n{1}", prettyG, prettyH), g.Size(), h.Size());
        // assert equal nodes on each level
        for (int level = 0; level < g.NumLevels(); level++)
        {
            IList<int> hNodes = SortedNodesOnLevel(h, level);
            IList<int> gNodes = SortedNodesOnLevel(g, level);
            AssertEquals(String.Format(Locale.ROOT, "nodes in the graphs are different on level {0}:\n{1}\n{2}", level, prettyG, prettyH), gNodes, hNodes);
        }

        // assert equal nodes' neighbours on each level
        for (int level = 0; level < g.NumLevels(); level++)
        {
            Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesOnLevel = g.GetNodesOnLevel(level);
            while (nodesOnLevel.HasNext())
            {
                int node = nodesOnLevel.NextInt();
                g.Seek(level, node);
                h.Seek(level, node);
                AssertEquals(String.Format(Locale.ROOT, "arcs differ for node {0} on level {1}:\n{2}\n{3}", node, level, prettyG, prettyH), GetNeighborNodes(g), GetNeighborNodes(h));
            }
        }
    }

    // Make sure we actually approximately find the closest k elements. Mostly this is about
    // ensuring that we have all the distance functions, comparators, priority queues and so on
    // oriented in the right directions
    public virtual void TestAknnDiverse()
    {
        int nDoc = 100;
        similarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        KnnVectorValues vectors = CircularVectorValues(nDoc);
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 10, 100, Random().NextInt());
        OnHeapHnswGraph hnsw = builder.Build(vectors.Size());
        // run some searches
        KnnCollector nn = HnswGraphSearcher.Search(BuildScorer(vectors, GetTargetVector()), 10, hnsw, null, int.MaxValue);
        TopDocs topDocs = nn.TopDocs();
        AssertEquals("Number of found results is not equal to [10].", 10, topDocs.scoreDocs.Length);
        int sum = 0;
        foreach (ScoreDoc node in topDocs.scoreDocs)
        {
            sum += node.doc;
        }

        // We expect to get approximately 100% recall;
        // the lowest docIds are closest to zero; sum(0,9) = 45
        AssertTrue("sum(result docs)=" + sum, sum < 75);
        for (int i = 0; i < nDoc; i++)
        {
            NeighborArray neighbors = hnsw.GetNeighbors(0, i);
            int[] nnodes = neighbors.Nodes();
            for (int j = 0; j < neighbors.Size(); j++)
            {
                // all neighbors should be valid node ids.
                AssertTrue(nnodes[j] < nDoc);
            }
        }
    }

    public virtual void TestSearchWithAcceptOrds()
    {
        int nDoc = 100;
        KnnVectorValues vectors = CircularVectorValues(nDoc);
        similarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 16, 100, Random().NextInt());
        OnHeapHnswGraph hnsw = builder.Build(vectors.Size());
        // the first 10 docs must not be deleted to ensure the expected recall
        Bits acceptOrds = CreateRandomAcceptOrds(10, nDoc);
        KnnCollector nn = HnswGraphSearcher.Search(BuildScorer(vectors, GetTargetVector()), 10, hnsw, acceptOrds, int.MaxValue);
        TopDocs nodes = nn.TopDocs();
        AssertEquals("Number of found results is not equal to [10].", 10, nodes.scoreDocs.Length);
        int sum = 0;
        foreach (ScoreDoc node in nodes.scoreDocs)
        {
            AssertTrue("the results include a deleted document: " + node, acceptOrds[node.doc]);
            sum += node.doc;
        }

        // We expect to get approximately 100% recall;
        // the lowest docIds are closest to zero; sum(0,9) = 45
        AssertTrue("sum(result docs)=" + sum, sum < 75);
    }

    public virtual void TestSearchWithSelectiveAcceptOrds()
    {
        int nDoc = 100;
        KnnVectorValues vectors = CircularVectorValues(nDoc);
        similarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 16, 100, Random().NextInt());
        OnHeapHnswGraph hnsw = builder.Build(vectors.Size());
        // Only mark a few vectors as accepted
        Lucene.Util.BitSet acceptOrds = new FixedBitSet(nDoc);
        for (int i = 0; i < nDoc; i += Random().NextInt(15, 20))
        {
            acceptOrds.Set(i);
        }

        // Check the search finds all accepted vectors
        int numAccepted = acceptOrds.Cardinality();
        KnnCollector nn = HnswGraphSearcher.Search(BuildScorer(vectors, GetTargetVector()), numAccepted, hnsw, acceptOrds, int.MaxValue);
        TopDocs nodes = nn.TopDocs();
        AssertEquals(numAccepted, nodes.scoreDocs.Length);
        foreach (ScoreDoc node in nodes.scoreDocs)
        {
            AssertTrue("the results include a deleted document: " + node, acceptOrds[node.doc]);
        }
    }

    public virtual void TestBuildingJoinSet()
    {
        int dim = Random().NextInt(100) + 1;
        int nDoc = Random().NextInt(500) + 100;
        int M = Random().NextInt(16) + 16;
        int beamWidth = Random().NextInt(100) + 16;
        long seed = Random().NextLong();
        KnnVectorValues vectors = VectorValues(nDoc, dim);
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, M, beamWidth, seed);
        HnswGraph graph = builder.Build(vectors.Size());
        IntHashSet j = UpdateGraphsUtils.ComputeJoinSet(graph);
        AssertTrue("Join set size [" + j.Size() + "] is not less than graph size [" + graph.Size() + "]", j.Size() < graph.Size());
    }

    public virtual void TestHnswGraphBuilderInitializationFromGraph_withOffsetZero()
    {
        int totalSize = AtLeast(100);
        int initializerSize = Random().NextInt(5, totalSize);
        int docIdOffset = 0;
        int dim = AtLeast(10);
        int beamWidth = 30;
        long seed = Random().NextLong();
        KnnVectorValues initializerVectors = VectorValues(initializerSize, dim);
        RandomVectorScorerSupplier initialscorerSupplier = BuildScorerSupplier(initializerVectors);
        HnswGraphBuilder initializerBuilder = HnswGraphBuilder.Create(initialscorerSupplier, 10, beamWidth, seed);
        OnHeapHnswGraph initializerGraph = initializerBuilder.Build(initializerVectors.Size());
        KnnVectorValues finalVectorValues = VectorValues(totalSize, dim, initializerVectors, docIdOffset);
        int[] initializerOrdMap = CreateOffsetOrdinalMap(initializerSize, finalVectorValues, docIdOffset);
        RandomVectorScorerSupplier finalscorerSupplier = BuildScorerSupplier(finalVectorValues);
        // we cannot call getNodesOnLevel before the graph reaches the size it claimed, so here we
        // create
        // another graph to do the assertion
        OnHeapHnswGraph graphAfterInit = InitializedHnswGraphBuilder.InitGraph(initializerGraph, initializerOrdMap, initializerGraph.Size(), beamWidth, initialscorerSupplier);
        HnswGraphBuilder finalBuilder = InitializedHnswGraphBuilder.FromGraph(finalscorerSupplier, 30, seed, initializerGraph, initializerOrdMap, BitSet.Of(DocIdSetIterator.Range(docIdOffset, initializerSize + docIdOffset), totalSize + 1), totalSize);
        // When offset is 0, the graphs should be identical before vectors are added
        AssertGraphEqual(initializerGraph, graphAfterInit);
        OnHeapHnswGraph finalGraph = finalBuilder.Build(finalVectorValues.Size());
        AssertGraphContainsGraph(finalGraph, initializerGraph, initializerOrdMap);
    }

    public virtual void TestHnswGraphBuilderInitializationFromGraph_withNonZeroOffset()
    {
        int totalSize = AtLeast(100);
        int initializerSize = Random().NextInt(5, totalSize);
        int docIdOffset = Random().NextInt(1, totalSize - initializerSize + 1);
        int dim = AtLeast(10);
        long seed = Random().NextLong();
        KnnVectorValues initializerVectors = VectorValues(initializerSize, dim);
        RandomVectorScorerSupplier initialscorerSupplier = BuildScorerSupplier(initializerVectors);
        HnswGraphBuilder initializerBuilder = HnswGraphBuilder.Create(initialscorerSupplier, 10, 30, seed);
        OnHeapHnswGraph initializerGraph = initializerBuilder.Build(initializerVectors.Size());
        KnnVectorValues finalVectorValues = VectorValues(totalSize, dim, initializerVectors.Copy(), docIdOffset);
        int[] initializerOrdMap = CreateOffsetOrdinalMap(initializerSize, finalVectorValues, docIdOffset);
        RandomVectorScorerSupplier finalscorerSupplier = BuildScorerSupplier(finalVectorValues);
        HnswGraphBuilder finalBuilder = InitializedHnswGraphBuilder.FromGraph(finalscorerSupplier, 30, seed, initializerGraph, initializerOrdMap, BitSet.Of(DocIdSetIterator.Range(docIdOffset, initializerSize + docIdOffset), totalSize + 1), totalSize);
        AssertGraphInitializedFromGraph(finalBuilder.GetGraph(), initializerGraph, initializerOrdMap);
        // Confirm that the graph is appropriately constructed by checking that the nodes in the old
        // graph are present in the levels of the new graph
        OnHeapHnswGraph finalGraph = finalBuilder.Build(finalVectorValues.Size());
        AssertGraphContainsGraph(finalGraph, initializerGraph, initializerOrdMap);
    }

    private void AssertGraphContainsGraph(HnswGraph g, HnswGraph initializer, int[] newOrdinals)
    {
        for (int i = 0; i < initializer.NumLevels(); i++)
        {
            int[] finalGraphNodesOnLevel = NodesIteratorToArray(g.GetNodesOnLevel(i));
            int[] initializerGraphNodesOnLevel = MapArrayAndSort(NodesIteratorToArray(initializer.GetNodesOnLevel(i)), newOrdinals);
            int overlap = ComputeOverlap(finalGraphNodesOnLevel, initializerGraphNodesOnLevel);
            AssertEquals(initializerGraphNodesOnLevel.Length, overlap);
        }
    }

    private void AssertGraphInitializedFromGraph(HnswGraph g, HnswGraph initializer, int[] newOrdinals)
    {
        AssertEquals("the number of levels in the graphs are different!", initializer.NumLevels(), g.NumLevels());
        // Confirm that the size of the new graph includes all nodes up to an including the max new
        // ordinal in the old to
        // new ordinal mapping
        AssertEquals("the number of nodes in the graphs are different!", initializer.Size(), g.Size());
        // assert that the neighbors from the old graph are successfully transferred to the new graph
        for (int level = 0; level < g.NumLevels(); level++)
        {
            Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesOnLevel = initializer.GetNodesOnLevel(level);
            while (nodesOnLevel.HasNext())
            {
                int node = nodesOnLevel.NextInt();
                g.Seek(level, newOrdinals[node]);
                initializer.Seek(level, node);
                AssertEquals("arcs differ for node " + node, GetNeighborNodes(g), GetNeighborNodes(initializer).Stream().Map(((n) => newOrdinals[n])).Collect(Collectors.ToSet<int>()));
            }
        }
    }

    private int[] NodesIteratorToArray(Lucene.Util.Hnsw.HnswGraph.NodesIterator nodesIterator)
    {
        int[] arr = new int[nodesIterator.Size()];
        int i = 0;
        while (nodesIterator.HasNext())
        {
            arr[i++] = nodesIterator.NextInt();
        }

        return arr;
    }

    private int[] MapArrayAndSort(int[] arr, int[] offset)
    {
        int[] mappedA = new int[arr.Length];
        for (int i = 0; i < arr.Length; i++)
        {
            mappedA[i] = offset[arr[i]];
        }

        DummyArrays.Sort(mappedA);
        return mappedA;
    }

    private int[] CreateOffsetOrdinalMap(int docIdSize, KnnVectorValues totalVectorValues, int docIdOffset)
    {
        // Compute the offset for the ordinal map to be the number of non-null vectors in the total
        // vector values before the docIdOffset
        int ordinalOffset = 0;
        KnnVectorValues.DocIndexIterator it = totalVectorValues.GetEnumerator();
        while (it.NextDoc() < docIdOffset)
        {
            ordinalOffset++;
        }

        int[] offsetOrdinalMap = new int[docIdSize];
        for (int curr = 0; it.DocID() < docIdOffset + docIdSize; it.NextDoc())
        {
            offsetOrdinalMap[curr] = ordinalOffset + curr++;
        }

        return offsetOrdinalMap;
    }

    public virtual void TestVisitedLimit()
    {
        int nDoc = 500;
        similarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        KnnVectorValues vectors = CircularVectorValues(nDoc);
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 16, 100, Random().NextInt());
        OnHeapHnswGraph hnsw = builder.Build(vectors.Size());
        int topK = 50;
        int visitedLimit = topK + Random().NextInt(5);
        KnnCollector nn = HnswGraphSearcher.Search(BuildScorer(vectors, GetTargetVector()), topK, hnsw, CreateRandomAcceptOrds(0, nDoc), visitedLimit);
        AssertTrue(nn.EarlyTerminated());
        // The visited count shouldn't exceed the limit
        AssertTrue(nn.VisitedCount() <= visitedLimit);
    }

    public virtual void TestFindAll()
    {
        int numVectors = 10;
        KnnVectorValues vectorValues = CircularVectorValues(numVectors);
        T target = GetTargetVector();
        float minScore = Float.POSITIVE_INFINITY;
        for (int i = 0; i < numVectors; i++)
        {
            float score = GetVectorEncoding() switch
            {
                BYTE => similarityFunction.Compare(((ByteVectorValues)(vectorValues)).VectorValue(i), (byte[])(object)(target)),
                FLOAT16 => similarityFunction.Compare(((Float16VectorValues)vectorValues).VectorValue(i), (short[])(object)target),
                FLOAT32 => similarityFunction.Compare(((FloatVectorValues)(vectorValues)).VectorValue(i), (float[])(object)(target))
            };
            minScore = Math.Min(minScore, score);
        }

        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectorValues);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 16, 100, Random().NextInt());
        OnHeapHnswGraph hnsw = builder.Build(numVectors);
        float finalMinScore = MathUtils.NextDown(minScore);
        AbstractKnnCollector collector = new AnonymousAbstractKnnCollector(numVectors, long.MaxValue, KnnSearchStrategy.Hnsw.DEFAULT, finalMinScore);
        HnswGraphSearcher.Search(BuildScorer(vectorValues, target), collector, hnsw, new Bits.MatchAllBits(numVectors));
        AssertEquals(numVectors, collector.NumCollected());
    }

    private sealed class AnonymousAbstractKnnCollector : AbstractKnnCollector
    {
        internal int collected;
        public override bool Collect(int docId, float similarity)
        {
            collected++;
            return true;
        }

        public override int NumCollected()
        {
            return collected;
        }

        public override float MinCompetitiveSimilarity()
        {
            return finalMinScore;
        }

        public override TopDocs TopDocs()
        {
            return null;
        }

        private readonly int numVectors;
        private readonly long visitLimit;
        private readonly Lucene.Search.Knn.KnnSearchStrategy searchStrategy;
        private readonly float finalMinScore;
        public AnonymousAbstractKnnCollector(int numVectors, long visitLimit, Lucene.Search.Knn.KnnSearchStrategy searchStrategy, float finalMinScore) : base(numVectors, visitLimit, searchStrategy)
        {
            this.numVectors = numVectors;
            this.finalMinScore = finalMinScore;
        }
    }

    public virtual void TestHnswGraphBuilderInvalid()
    {
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(VectorValues(1, 1));
        // M must be > 0
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => HnswGraphBuilder.Create(scorerSupplier, 0, 10, 0)));
        // beamWidth must be > 0
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => HnswGraphBuilder.Create(scorerSupplier, 10, 0, 0)));
    }

    public virtual void TestAbortCheckSetAtMostOnce()
    {
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(VectorValues(1, 1));
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 10, 10, 0);
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), () => builder.SetAbortCheck(null));
        builder.SetAbortCheck(() =>
        {
        });
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), () => builder.SetAbortCheck(() =>
        {
        }));
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestRamUsageEstimate()
    {
        int size = AtLeast(2000);
        int dim = RandomIntBetween(100, 1024);
        int M = RandomIntBetween(4, 96);
        similarityFunction = RandomizedTest.RandomFrom(Enum.GetValues<VectorSimilarityFunction>());
        KnnVectorValues vectors = VectorValues(size, dim);
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, M, M * 2, Random().NextLong());
        OnHeapHnswGraph hnsw = builder.Build(vectors.Size());
        long estimated = RamUsageEstimator.SizeOfObject(hnsw);
        long actual = RamUsed(hnsw);
        AssertEquals((double)(actual), (double)(estimated), (double)(actual) * 0.3);
    }

    public virtual void TestDiversity()
    {
        similarityFunction = VectorSimilarityFunction.DOT_PRODUCT;
        // Some carefully checked test cases with simple 2d vectors on the unit circle:
        float[][] values = new[]
        {
            UnitVector2d(0.5),
            UnitVector2d(0.75),
            UnitVector2d(0.2),
            UnitVector2d(0.9),
            UnitVector2d(0.8),
            UnitVector2d(0.77),
            UnitVector2d(0.6)
        };
        KnnVectorValues vectors = VectorValues(values);
        // First add nodes until everybody gets a full neighbor list
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 2, 10, Random().NextInt());
        // node 0 is added by the builder constructor
        builder.AddGraphNode(0);
        builder.AddGraphNode(1);
        builder.AddGraphNode(2);
        // now every node has tried to attach every other node as a neighbor, but
        // some were excluded based on diversity check.
        AssertLevel0Neighbors(builder.hnsw, 0, 1, 2);
        AssertLevel0Neighbors(builder.hnsw, 1, 0);
        AssertLevel0Neighbors(builder.hnsw, 2, 0);
        builder.AddGraphNode(3);
        AssertLevel0Neighbors(builder.hnsw, 0, 1, 2);
        // we added 3 here
        AssertLevel0Neighbors(builder.hnsw, 1, 0, 3);
        AssertLevel0Neighbors(builder.hnsw, 2, 0);
        AssertLevel0Neighbors(builder.hnsw, 3, 1);
        // supplant an existing neighbor
        builder.AddGraphNode(4);
        // 4 is the same distance from 0 that 2 is; we leave the existing node in place
        AssertLevel0Neighbors(builder.hnsw, 0, 1, 2);
        AssertLevel0Neighbors(builder.hnsw, 1, 0, 3, 4);
        AssertLevel0Neighbors(builder.hnsw, 2, 0);
        // 1 survives the diversity check
        AssertLevel0Neighbors(builder.hnsw, 3, 1, 4);
        AssertLevel0Neighbors(builder.hnsw, 4, 1, 3);
        builder.AddGraphNode(5);
        AssertLevel0Neighbors(builder.hnsw, 0, 1, 2);
        AssertLevel0Neighbors(builder.hnsw, 1, 0, 3, 4, 5);
        AssertLevel0Neighbors(builder.hnsw, 2, 0);
        // even though 5 is closer, 3 is not a neighbor of 5, so no update to *its* neighbors occurs
        AssertLevel0Neighbors(builder.hnsw, 3, 1, 4);
        AssertLevel0Neighbors(builder.hnsw, 4, 1, 3, 5);
        AssertLevel0Neighbors(builder.hnsw, 5, 1, 4);
    }

    public virtual void TestDiversityFallback()
    {
        similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        // Some test cases can't be exercised in two dimensions;
        // in particular if a new neighbor displaces an existing neighbor
        // by being closer to the target, yet none of the existing neighbors is closer to the new vector
        // than to the target -- ie they all remain diverse, so we simply drop the farthest one.
        float[][] values = new[]
        {
            new float[]
            {
                0,
                0,
                0
            },
            new float[]
            {
                0,
                10,
                0
            },
            new float[]
            {
                0,
                0,
                20
            },
            new float[]
            {
                10,
                0,
                0
            },
            new float[]
            {
                0,
                4,
                0
            }
        };
        KnnVectorValues vectors = VectorValues(values);
        // First add nodes until everybody gets a full neighbor list
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 1, 10, Random().NextInt());
        builder.AddGraphNode(0);
        builder.AddGraphNode(1);
        builder.AddGraphNode(2);
        AssertLevel0Neighbors(builder.hnsw, 0, 1, 2);
        // 2 is closer to 0 than 1, so it is excluded as non-diverse
        AssertLevel0Neighbors(builder.hnsw, 1, 0);
        // 1 is closer to 0 than 2, so it is excluded as non-diverse
        AssertLevel0Neighbors(builder.hnsw, 2, 0);
        builder.AddGraphNode(3);
        // this is one case we are testing; 2 has been displaced by 3
        AssertLevel0Neighbors(builder.hnsw, 0, 1, 3);
        AssertLevel0Neighbors(builder.hnsw, 1, 0);
        AssertLevel0Neighbors(builder.hnsw, 2, 0);
        AssertLevel0Neighbors(builder.hnsw, 3, 0);
    }

    public virtual void TestDiversity3d()
    {
        similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        // test the case when a neighbor *becomes* non-diverse when a newer better neighbor arrives
        float[][] values = new float[][]
        {
            new float[]
            {
                0,
                0,
                0
            },
            new float[]
            {
                0,
                10,
                0
            },
            new float[]
            {
                0,
                0,
                20
            },
            new float[]
            {
                0,
                9,
                0
            }
        };
        KnnVectorValues vectors = VectorValues(values);
        // First add nodes until everybody gets a full neighbor list
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 1, 10, Random().NextInt());
        builder.AddGraphNode(0);
        builder.AddGraphNode(1);
        builder.AddGraphNode(2);
        AssertLevel0Neighbors(builder.hnsw, 0, 1, 2);
        // 2 is closer to 0 than 1, so it is excluded as non-diverse
        AssertLevel0Neighbors(builder.hnsw, 1, 0);
        // 1 is closer to 0 than 2, so it is excluded as non-diverse
        AssertLevel0Neighbors(builder.hnsw, 2, 0);
        builder.AddGraphNode(3);
        // this is one case we are testing; 1 has been displaced by 3
        AssertLevel0Neighbors(builder.hnsw, 0, 2, 3);
        AssertLevel0Neighbors(builder.hnsw, 1, 0, 3);
        AssertLevel0Neighbors(builder.hnsw, 2, 0);
        AssertLevel0Neighbors(builder.hnsw, 3, 0, 1);
    }

    private void AssertLevel0Neighbors(OnHeapHnswGraph graph, int node, params int[] expected)
    {
        DummyArrays.Sort(expected);
        NeighborArray nn = graph.GetNeighbors(0, node);
        int[] actual = ArrayUtil.CopyOfSubArray(nn.Nodes(), 0, nn.Size());
        DummyArrays.Sort(actual);
        AssertArrayEquals("expected: " + DummyArrays.ToString(expected) + " actual: " + DummyArrays.ToString(actual), expected, actual);
    }

    public virtual void TestRandom()
    {
        int size = AtLeast(100);
        int dim = AtLeast(10);
        KnnVectorValues vectors = VectorValues(size, dim);
        int topK = 5;
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 10, 30, Random().NextLong());
        OnHeapHnswGraph hnsw = builder.Build(vectors.Size());
        Bits acceptOrds = Random().NextBoolean() ? null : CreateRandomAcceptOrds(0, size);
        int totalMatches = 0;
        for (int i = 0; i < 100; i++)
        {
            KnnCollector actual;
            T query = RandomVector(dim);
            actual = HnswGraphSearcher.Search(BuildScorer(vectors, query), 100, hnsw, acceptOrds, int.MaxValue);
            TopDocs topDocs = actual.TopDocs();
            NeighborQueue expected = new NeighborQueue(topK, false);
            for (int j = 0; j < size; j++)
            {
                if (VectorValue(vectors, j) != null && (acceptOrds == null || acceptOrds[j]))
                {
                    if (GetVectorEncoding() == VectorEncoding.BYTE)
                    {
                        expected.Add(j, similarityFunction.Compare((byte[])(object)(query), (byte[])(object)(VectorValue(vectors, j))));
                    }
                    else if (GetVectorEncoding() == VectorEncoding.FLOAT16)
                    {
                        expected.Add(j, similarityFunction.Compare((short[])(object)query, (short[])(object)VectorValue(vectors, j)));
                    }
                    else
                    {
                        expected.Add(j, similarityFunction.Compare((float[])(object)(query), (float[])(object)(VectorValue(vectors, j))));
                    }

                    if (expected.Size() > topK)
                    {
                        expected.Pop();
                    }
                }
            }

            int[] actualTopKDocs = new int[topK];
            for (int j = 0; j < topK; j++)
            {
                actualTopKDocs[j] = topDocs.scoreDocs[j].doc;
            }

            totalMatches += ComputeOverlap(actualTopKDocs, expected.Nodes());
        }

        double overlap = totalMatches / (double)((100 * topK));
        DummySystem.@out.Println("overlap=" + overlap + " totalMatches=" + totalMatches);
        AssertTrue("overlap=" + overlap, overlap > 0.9);
    }

    /* test thread-safety of searching OnHeapHnswGraph */
    public virtual void TestOnHeapHnswGraphSearch()
    {
        int size = AtLeast(100);
        int dim = AtLeast(10);
        KnnVectorValues vectors = VectorValues(size, dim);
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 10, 30, Random().NextLong());
        OnHeapHnswGraph hnsw = builder.Build(vectors.Size());
        Bits acceptOrds = Random().NextBoolean() ? null : CreateRandomAcceptOrds(0, size);
        IList<T> queries = new List<T>();
        IList<KnnCollector> expects = new List<KnnCollector>();
        for (int i = 0; i < 100; i++)
        {
            KnnCollector expect;
            T query = RandomVector(dim);
            queries.Add(query);
            expect = HnswGraphSearcher.Search(BuildScorer(vectors, query), 100, hnsw, acceptOrds, int.MaxValue);
            expects.Add(expect);
        }

        ExecutorService exec = Executors.NewFixedThreadPool(4, new NamedThreadFactory("onHeapHnswSearch"));
        IList<Future<KnnCollector>> futures = new List<Future<KnnCollector>>();
        foreach (T query in queries)
        {
            futures.Add(exec.Submit((() =>
            {
                KnnCollector actual;
                try
                {
                    actual = HnswGraphSearcher.Search(BuildScorer(vectors, query), 100, hnsw, acceptOrds, int.MaxValue);
                }
                catch (System.IO.IOException ioe)
                {
                    throw new Exception(nameof(IOException), ioe);
                }

                return actual;
            })));
        }

        IList<KnnCollector> actuals = new List<KnnCollector>();
        foreach (Future<KnnCollector> future in futures)
        {
            actuals.Add(future.Get(10, TimeUnit.SECONDS));
        }

        exec.ShutdownNow();
        for (int i = 0; i < expects.Count; i++)
        {
            TopDocs expect = expects[i].TopDocs();
            TopDocs actual = actuals[i].TopDocs();
            int[] expectedDocs = new int[expect.scoreDocs.Length];
            for (int j = 0; j < expect.scoreDocs.Length; j++)
            {
                expectedDocs[j] = expect.scoreDocs[j].doc;
            }

            int[] actualDocs = new int[actual.scoreDocs.Length];
            for (int j = 0; j < actual.scoreDocs.Length; j++)
            {
                actualDocs[j] = actual.scoreDocs[j].doc;
            }

            AssertArrayEquals(expectedDocs, actualDocs);
        }
    }

    /*
     * A very basic test ensure the concurrent merge does not throw exceptions, it by no means guarantees the
     * true correctness of the concurrent merge and that must be checked manually by running a KNN benchmark
     * and comparing the recall
     */
    public virtual void TestConcurrentMergeBuilder()
    {
        int size = AtLeast(1000);
        int dim = AtLeast(10);
        KnnVectorValues vectors = VectorValues(size, dim);
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        ExecutorService exec = Executors.NewFixedThreadPool(4, new NamedThreadFactory("hnswMerge"));
        TaskExecutor taskExecutor = new TaskExecutor(exec);
        HnswGraphBuilder.randSeed = Random().NextLong();
        HnswConcurrentMergeBuilder builder = new HnswConcurrentMergeBuilder(taskExecutor, 4, scorerSupplier, 30, new OnHeapHnswGraph(10, size), null);
        builder.SetBatchSize(100);
        builder.Build(size);
        exec.ShutdownNow();
        OnHeapHnswGraph graph = builder.GetCompletedGraph();
        AssertTrue(graph.EntryNode() != -1);
        AssertEquals(size, graph.Size());
        AssertEquals(size - 1, graph.MaxNodeId());
        for (int l = 0; l < graph.NumLevels(); l++)
        {
            AssertNotNull(graph.GetNodesOnLevel(l));
        }

        // cannot build twice
        ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() => builder.Build(size)));
    }

    /// <summary>
    /// A node whose level is above the graph's max level must retry its insertion when another thread
    /// promotes a new entry node first. Simulates that race on a single thread and checks that the
    /// retry still scores against the node being inserted.
    /// </summary>
    public virtual void TestRetryAfterLosingEntryNodePromotion()
    {
        similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        int size = 64;
        KnnVectorValues vectors = VectorValues(size, 16);
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        OnHeapHnswGraph hnsw = new OnHeapHnswGraph(2, size);
        // reserved for the simulated concurrent insertion
        int otherNode = size - 1;
        int[] inserting = new int[] { -1 };
        int[] promotedLevel = new int[] { -1 };
        UpdateableRandomVectorScorer @delegate = scorerSupplier.Scorer();
        UpdateableRandomVectorScorer racingScorer = new AnonymousUpdateableRandomVectorScorer1(inserting, hnsw, promotedLevel, otherNode, @delegate);
        RandomVectorScorerSupplier racingSupplier = new AnonymousRandomVectorScorerSupplier(racingScorer);
        HnswGraphBuilder builder = new HnswGraphBuilder(racingSupplier, 10, Random().NextLong(), hnsw);
        // start from a single level graph, so that every node above level 0 tries to promote itself
        hnsw.AddNode(0, 0);
        AssertTrue(hnsw.TrySetNewEntryNode(0, 0));
        int node = 0;
        while (promotedLevel[0] == -1)
        {
            node++;
            AssertTrue("no node tried to promote itself", node < otherNode);
            inserting[0] = node;
            builder.AddGraphNode(node);
        }
        // the retry linked the node on the new level
        AssertTrue(hnsw.GetNeighbors(promotedLevel[0], node).Size() > 0);

        UpdateableRandomVectorScorer scorer = scorerSupplier.Scorer();
        scorer.SetScoringOrdinal(node);
        for (int level = 0; hnsw.NodeExistAtLevel(level, node); level++)
        {
            NeighborArray neighbors = hnsw.GetNeighbors(level, node);
            for (int i = 0; i < neighbors.Size(); i++)
            {
                int neighbor = neighbors.Nodes()[i];
                AssertEquals("score of " + node + " -> " + neighbor + " on level " + level, scorer.Score(neighbor), neighbors.GetScores(i), 0F);
            }
        }
    }

    private sealed class AnonymousUpdateableRandomVectorScorer1(int[] inserting, OnHeapHnswGraph hnsw, int[] promotedLevel, int otherNode, UpdateableRandomVectorScorer @delegate) : UpdateableRandomVectorScorer
    {
        public void SetScoringOrdinal(int ord)
        {
            int inserted = inserting[0];
            int maxLevel = hnsw.NumLevels() - 1;
            // the node being inserted is now linking its neighbors and will try to promote itself
            // afterwards, let another thread win the promotion first
            if (promotedLevel[0] == -1 && ord != inserted && hnsw.NodeExistAtLevel(maxLevel + 1, inserted))
            {
                for (int level = 0; level <= maxLevel + 1; level++)
                {
                    hnsw.AddNode(level, otherNode);
                }

                AssertTrue(hnsw.TryPromoteNewEntryNode(otherNode, maxLevel + 1, maxLevel));
                promotedLevel[0] = maxLevel + 1;
            }

            @delegate.SetScoringOrdinal(ord);
        }

        public float Score(int node)
        {
            return @delegate.Score(node);
        }

        public int MaxOrd()
        {
            return @delegate.MaxOrd();
        }
    }

    private sealed class AnonymousRandomVectorScorerSupplier(UpdateableRandomVectorScorer racingScorer) : RandomVectorScorerSupplier
    {
        public UpdateableRandomVectorScorer Scorer()
        {
            return racingScorer;
        }

        public RandomVectorScorerSupplier Copy()
        {
            throw new NotSupportedException();
        }
    }

    private static readonly int MERGE_DIM = 16;
    private static readonly int MERGE_M = 16;
    private static readonly int MERGE_BEAM_WIDTH = 100;
    private static readonly string MERGE_FIELD = "vector";
    private static readonly string MERGE_ID_FIELD = "id";

    /// <summary>
    /// The concurrent merger must reuse the structure of every graph without deletions, as the serial
    /// merger does, rather than only the structure of the largest one. Rebuilding the other graphs
    /// from scratch shows up as many more vector comparisons than the serial merge.
    /// </summary>
    public virtual void TestConcurrentMergeScoresAboutAsManyVectorsAsSerialMerge()
    {
        int[] segmentSizes = new int[] { TestUtil.NextInt(Random(), 1500, 2000), TestUtil.NextInt(Random(), 1000, 1500), TestUtil.NextInt(Random(), 500, 1000) };
        IList<T> vectors = RandomVectors(DummyArrays.Stream(segmentSizes).Sum());
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            BuildMergeIndex(dir, vectors, segmentSizes, Set.Of<int>());
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                MergeResult<T> serial = Merge(reader, vectors, 0);
                MergeResult<T> concurrent = Merge(reader, vectors, TestUtil.NextInt(Random(), 1, 4));
                string message = String.Format(Locale.ROOT, "serial merge scored {0} vectors, concurrent merge scored {1}", serial.scoreCount, concurrent.scoreCount);
                if (VERBOSE)
                {
                    DummySystem.@out.Println(message);
                }

                AssertTrue(message, concurrent.scoreCount < serial.scoreCount * 1.25);
            }
        }
    }

    /// <summary>
    /// With one worker the concurrent join inserts the same nodes in the same order, from the same
    /// entry points, as the serial merger, so it must build exactly the same graph.
    /// </summary>
    public virtual void TestConcurrentMergeWithOneWorkerBuildsSameGraphAsSerialMerge()
    {
        int[] segmentSizes = new int[] { TestUtil.NextInt(Random(), 500, 1000), TestUtil.NextInt(Random(), 200, 500), TestUtil.NextInt(Random(), 50, 200) };
        IList<T> vectors = RandomVectors(DummyArrays.Stream(segmentSizes).Sum());
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            BuildMergeIndex(dir, vectors, segmentSizes, Set.Of<int>());
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                OnHeapHnswGraph serial = Merge(reader, vectors, 0).graph;
                OnHeapHnswGraph concurrent = Merge(reader, vectors, 1).graph;
                AssertEquals(serial.NumLevels(), concurrent.NumLevels());
                AssertEquals(serial.EntryNode(), concurrent.EntryNode());
                for (int level = 0; level < serial.NumLevels(); level++)
                {
                    AssertEquals(NeighborsByNode(serial, level), NeighborsByNode(concurrent, level));
                }
            }
        }
    }

    /// <summary>
    /// The concurrent merge must not trade graph quality for its speed.
    /// </summary>
    public virtual void TestConcurrentMergeRecallComparableToSerialMerge()
    {
        int[] segmentSizes = new int[] { TestUtil.NextInt(Random(), 1000, 1500), TestUtil.NextInt(Random(), 500, 1000), TestUtil.NextInt(Random(), 200, 500), TestUtil.NextInt(Random(), 50, 200) };
        IList<T> vectors = RandomVectors(DummyArrays.Stream(segmentSizes).Sum());
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            BuildMergeIndex(dir, vectors, segmentSizes, Set.Of<int>());
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                MergeResult<T> serial = Merge(reader, vectors, 0);
                MergeResult<T> concurrent = Merge(reader, vectors, TestUtil.NextInt(Random(), 2, 4));
                AssertEquals(vectors.Count, concurrent.graph.Size());
                AssertNoIsolatedNodes(concurrent.graph);
                AssertRecallComparable(serial, concurrent);
            }
        }
    }

    /// <summary>
    /// When the base graph has deletions, the concurrent merger repairs it with all workers before it
    /// joins the other graphs into it.
    /// </summary>
    public virtual void TestConcurrentMergeRecallWithDeletesInBaseGraph()
    {
        int[] segmentSizes = new int[] { TestUtil.NextInt(Random(), 1500, 2000), TestUtil.NextInt(Random(), 500, 800), TestUtil.NextInt(Random(), 200, 400) };
        IList<T> vectors = RandomVectors(DummyArrays.Stream(segmentSizes).Sum());
        // a fifth of the largest segment: few enough for it to stay the base graph
        HashSet<int> deleted = new HashSet<int>();
        while (deleted.Count < segmentSizes[0] / 5)
        {
            deleted.Add(Random().NextInt(segmentSizes[0]));
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            BuildMergeIndex(dir, vectors, segmentSizes, deleted);
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(deleted.Count, reader.Leaves()[0].Reader().NumDeletedDocs());
                MergeResult<T> serial = Merge(reader, vectors, 0);
                MergeResult<T> concurrent = Merge(reader, vectors, TestUtil.NextInt(Random(), 2, 4));
                AssertEquals(vectors.Count - deleted.Count, concurrent.graph.Size());
                AssertNoIsolatedNodes(concurrent.graph);
                AssertRecallComparable(serial, concurrent);
            }
        }
    }

    private void AssertRecallComparable(MergeResult<T> serial, MergeResult<T> concurrent)
    {
        IList<T> queries = RandomVectors(100);
        double serialRecall = Recall(serial.graph, serial.vectors, queries);
        double concurrentRecall = Recall(concurrent.graph, concurrent.vectors, queries);
        string message = String.Format(Locale.ROOT, "{0} {1}: serial recall {2:F3}, concurrent recall {3:F3}", GetVectorEncoding(), similarityFunction, serialRecall, concurrentRecall);
        if (VERBOSE)
        {
            DummySystem.@out.Println(message);
        }

        AssertTrue(message, concurrentRecall > 0.8);
        AssertTrue(message, concurrentRecall > serialRecall - 0.05);
    }

    /// <summary>
    /// The merged graph, the vectors it was built from, and how many vectors the merge scored.
    /// </summary>
    private record MergeResult<V>(OnHeapHnswGraph graph, IList<V> vectors, long scoreCount)
    {
    }

    /// <summary>
    /// Merges every segment of the reader, dropping deleted documents; uses the serial merger when
    /// {@code numWorkers} is 0. {@code vectors} holds the vector of every document, in doc ID order.
    /// </summary>
    private MergeResult<T> Merge(DirectoryReader reader, IList<T> vectors, int numWorkers)
    {
        IList<T> liveVectors = new List<T>();
        MergeState.DocMap[] docMaps = new MergeState.DocMap[reader.Leaves().Count];
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            Bits liveDocs = ctx.Reader().GetLiveDocs();
            int[] newDocIds = new int[ctx.Reader().MaxDoc()];
            for (int doc = 0; doc < newDocIds.Length; doc++)
            {
                if (liveDocs == null || liveDocs.Get(doc))
                {
                    newDocIds[doc] = liveVectors.Count;
                    liveVectors.Add(vectors[ctx.docBase + doc]);
                }
                else
                {
                    newDocIds[doc] = -1;
                }
            }

            docMaps[ctx.ord] = doc => newDocIds[doc];
        }

        KnnVectorValues mergedVectors = VectorValues(liveVectors);
        LongAdder scoreCount = new LongAdder();
        RandomVectorScorerSupplier scorerSupplier = new CountingScorerSupplier(BuildScorerSupplier(mergedVectors), scoreCount);
        FieldInfo fieldInfo = reader.Leaves()[0].Reader().GetFieldInfos().FieldInfo(MERGE_FIELD);
        ExecutorService exec = null;
        try
        {
            IncrementalHnswGraphMerger merger;
            if (numWorkers == 0)
            {
                merger = new IncrementalHnswGraphMerger(fieldInfo, scorerSupplier, MERGE_M, MERGE_BEAM_WIDTH);
            }
            else
            {
                exec = Executors.NewFixedThreadPool(numWorkers, new NamedThreadFactory("hnswMerge"));
                merger = new ConcurrentHnswMerger(fieldInfo, scorerSupplier, MERGE_M, MERGE_BEAM_WIDTH, new TaskExecutor(exec), numWorkers);
            }

            foreach (LeafReaderContext ctx in reader.Leaves())
            {
                CodecReader segment = (CodecReader)ctx.Reader();
                merger.AddReader(segment.GetVectorReader(), docMaps[ctx.ord], segment.GetLiveDocs());
            }

            OnHeapHnswGraph graph = merger.Merge(mergedVectors, InfoStream.NO_OUTPUT, mergedVectors.Size());
            return new MergeResult<T>(graph, liveVectors, scoreCount.Sum());
        }
        finally
        {
            if (exec != null)
            {
                TestUtil.ShutdownExecutorService(exec);
            }
        }
    }

    /// <summary>
    /// The sorted neighbors of every node on a level, keyed by node.
    /// </summary>
    private static Dictionary<int, IList<int>> NeighborsByNode(OnHeapHnswGraph graph, int level)
    {
        Dictionary<int, IList<int>> neighborsByNode = new Dictionary<int, IList<int>>();
        Lucene.Util.Hnsw.HnswGraph.NodesIterator nodes = graph.GetNodesOnLevel(level);
        while (nodes.HasNext())
        {
            int node = nodes.NextInt();
            IList<int> neighbors = new List<int>();
            graph.Seek(level, node);
            for (int n = graph.NextNeighbor(); n != NO_MORE_DOCS; n = graph.NextNeighbor())
            {
                neighbors.Add(n);
            }

            Collections.Sort(neighbors);
            neighborsByNode.Put(node, neighbors);
        }

        return neighborsByNode;
    }

    private static void AssertNoIsolatedNodes(OnHeapHnswGraph graph)
    {
        for (int node = 0; node < graph.Size(); node++)
        {
            graph.Seek(0, node);
            AssertNotEquals("node " + node + " has no neighbors", NO_MORE_DOCS, graph.NextNeighbor());
        }
    }

    /// <summary>
    /// Recall of the top 10, searching with a beam of 50.
    /// </summary>
    private double Recall(OnHeapHnswGraph graph, IList<T> vectors, IList<T> queries)
    {
        int topK = 10;
        int beamWidth = 50;
        KnnVectorValues values = VectorValues(vectors);
        int matches = 0;
        foreach (T query in queries)
        {
            ScoreDoc[] actual = HnswGraphSearcher.Search(BuildScorer(values, query), beamWidth, graph, null, int.MaxValue).TopDocs().scoreDocs;
            NeighborQueue expected = new NeighborQueue(topK, false);
            for (int ord = 0; ord < vectors.Count; ord++)
            {
                expected.Add(ord, Compare(query, vectors[ord]));
                if (expected.Size() > topK)
                {
                    expected.Pop();
                }
            }

            foreach (int ord in expected.Nodes())
            {
                for (int i = 0; i < Math.Min(topK, actual.Length); i++)
                {
                    if (actual[i].doc == ord)
                    {
                        matches++;
                        break;
                    }
                }
            }
        }

        return matches / (double)(topK * queries.Count);
    }

    private IList<T> RandomVectors(int count)
    {
        IList<T> vectors = new List<T>(count);
        for (int i = 0; i < count; i++)
        {
            vectors.Add(RandomVector(MERGE_DIM));
        }

        return vectors;
    }

    /// <summary>
    /// Flushes one segment per entry of {@code segmentSizes}, in order, then deletes the documents
    /// whose position in {@code vectors} is in {@code deleted}.
    /// </summary>
    private void BuildMergeIndex(Lucene.Store.Directory dir, IList<T> vectors, int[] segmentSizes, HashSet<int> deleted)
    {
        Lucene.Index.IndexWriterConfig cfg = new Lucene.Index.IndexWriterConfig();
        cfg.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene99HnswVectorsFormat(MERGE_M, MERGE_BEAM_WIDTH, 0)));
        cfg.SetMergePolicy(NoMergePolicy.INSTANCE);
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, cfg))
        {
            int ord = 0;
            foreach (int size in segmentSizes)
            {
                for (int i = 0; i < size; i++)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new StringField(MERGE_ID_FIELD, Convert.ToString(ord), Field.Store.NO));
                    doc.Add(KnnVectorField(MERGE_FIELD, vectors[ord++], similarityFunction));
                    w.AddDocument(doc);
                }

                w.Flush();
            }

            foreach (int deletedOrd in deleted)
            {
                w.DeleteDocuments(new Term(MERGE_ID_FIELD, Convert.ToString(deletedOrd)));
            }

            w.Commit();
        }
    }

    private KnnVectorValues VectorValues(IList<T> vectors)
    {
        return GetVectorEncoding() switch
        {
            BYTE => ByteVectorValues.FromBytes((IList<byte[]>)vectors, MERGE_DIM),
            FLOAT16 => Float16VectorValues.FromFloats16((IList<short[]>)vectors, MERGE_DIM),
            FLOAT32 => FloatVectorValues.FromFloats((IList<float[]>)vectors, MERGE_DIM)
        };
    }

    private float Compare(T a, T b)
    {
        return GetVectorEncoding() switch
        {
            BYTE => similarityFunction.Compare((byte[])(object)a, (byte[])(object)b),
            FLOAT16 => similarityFunction.Compare((short[])(object)a, (short[])(object)b),
            FLOAT32 => similarityFunction.Compare((float[])(object)a, (float[])(object)b)
        };
    }

    /// <summary>
    /// Counts how many vectors the scorers it creates have scored, across all copies.
    /// </summary>
    private record CountingScorerSupplier(RandomVectorScorerSupplier @in, LongAdder count) : RandomVectorScorerSupplier
    {
        public virtual UpdateableRandomVectorScorer Scorer()
        {
            UpdateableRandomVectorScorer scorer = @in.Scorer();
            return new AnonymousUpdateableRandomVectorScorer(this, scorer);
        }

        private sealed class AnonymousUpdateableRandomVectorScorer(CountingScorerSupplier pclass, UpdateableRandomVectorScorer scorer) : UpdateableRandomVectorScorer
        {
            public void SetScoringOrdinal(int node)
            {
                scorer.SetScoringOrdinal(node);
            }

            public float Score(int node)
            {
                pclass.count.Increment();
                return scorer.Score(node);
            }

            public float BulkScore(int[] nodes, float[] scores, int numNodes)
            {
                pclass.count.Add(numNodes);
                return scorer.BulkScore(nodes, scores, numNodes);
            }

            public int MaxOrd()
            {
                return scorer.MaxOrd();
            }

            public int OrdToDoc(int ord)
            {
                return scorer.OrdToDoc(ord);
            }

            public Bits GetAcceptOrds(Bits acceptDocs)
            {
                return scorer.GetAcceptOrds(acceptDocs);
            }
        }

        public virtual RandomVectorScorerSupplier Copy()
        {
            return new CountingScorerSupplier(@in.Copy(), count);
        }
    }

    public virtual void TestAllNodesVisitedInSingleLevel()
    {
        int size = AtLeast(100);
        int dim = AtLeast(50);
        // Search for a large number of results
        int topK = size - 1;
        KnnVectorValues docVectors = VectorValues(size, dim);
        HnswGraph graph = HnswGraphBuilder.Create(BuildScorerSupplier(docVectors), 10, 30, Random().NextLong()).Build(size);
        HnswGraph singleLevelGraph = new AnonymousDelegateHnswGraph(graph);
        KnnVectorValues queryVectors = VectorValues(1, dim);
        RandomVectorScorer queryScorer = BuildScorer(docVectors, VectorValue(queryVectors, 0));
        KnnCollector collector = new TopKnnCollector(topK, int.MaxValue);
        HnswGraphSearcher.Search(queryScorer, collector, singleLevelGraph, null);
        // Check that we visit all nodes
        AssertEquals(graph.Size(), collector.VisitedCount());
    }

    private sealed class AnonymousDelegateHnswGraph : DelegateHnswGraph
    {
        public AnonymousDelegateHnswGraph(HnswGraph @delegate) : base(@delegate)
        {
        }

        public override int NumLevels()
        {
            // Only retain the last level
            return 1;
        }
    }

    private int ComputeOverlap(int[] a, int[] b)
    {
        DummyArrays.Sort(a);
        DummyArrays.Sort(b);
        int overlap = 0;
        for (int i = 0, j = 0; i < a.Length && j < b.Length;)
        {
            if (a[i] == b[j])
            {
                ++overlap;
                ++i;
                ++j;
            }
            else if (a[i] > b[j])
            {
                ++j;
            }
            else
            {
                ++i;
            }
        }

        return overlap;
    }

    /// <summary>
    /// Returns vectors evenly distributed around the upper unit semicircle.
    /// </summary>
    internal class CircularFloatVectorValues : FloatVectorValues
    {
        private readonly int size;
        private readonly float[] value;
        internal int doc = -1;
        internal CircularFloatVectorValues(int size)
        {
            this.size = size;
            value = new float[2];
        }

        public override CircularFloatVectorValues Copy()
        {
            return new CircularFloatVectorValues(size);
        }

        public override int Dimension()
        {
            return 2;
        }

        public override int Size()
        {
            return size;
        }

        public virtual float[] VectorValue()
        {
            return VectorValue(doc);
        }

        public virtual int DocID()
        {
            return doc;
        }

        public virtual int NextDoc()
        {
            return Advance(doc + 1);
        }

        public virtual int Advance(int target)
        {
            if (target >= 0 && target < size)
            {
                doc = target;
            }
            else
            {
                doc = NO_MORE_DOCS;
            }

            return doc;
        }

        public override float[] VectorValue(int ord)
        {
            return UnitVector2d(ord / (double)(size), value);
        }

        public override VectorScorer Scorer(float[] target)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// Returns vectors evenly distributed around the upper unit semicircle.
    /// </summary>
    internal class CircularFloat16VectorValues : Float16VectorValues
    {
        private readonly int size;
        private readonly short[] value;

        internal int doc = -1;

        internal CircularFloat16VectorValues(int size)
        {
            this.size = size;
            value = new short[2];
        }

        public override CircularFloat16VectorValues Copy()
        {
            return new CircularFloat16VectorValues(size);
        }

        public override int Dimension()
        {
            return 2;
        }

        public override int Size()
        {
            return size;
        }

        public virtual short[] VectorValue()
        {
            return VectorValue(doc);
        }

        public virtual int DocID()
        {
            return doc;
        }

        public virtual int NextDoc()
        {
            return Advance(doc + 1);
        }

        public virtual int Advance(int target)
        {
            if (target >= 0 && target < size)
            {
                doc = target;
            }
            else
            {
                doc = NO_MORE_DOCS;
            }

            return doc;
        }

        public override short[] VectorValue(int ord)
        {
            return UnitVector2d(ord / (double)size, value);
        }

        private static short[] UnitVector2d(double piRadians, short[] value)
        {
            value[0] = FloatUtils.FloatToFloat16((float)Math.Cos(Math.PI * piRadians));
            value[1] = FloatUtils.FloatToFloat16((float)Math.Sin(Math.PI * piRadians));
            return value;
        }

        public override VectorScorer Scorer(short[] target)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// Returns vectors evenly distributed around the upper unit semicircle.
    /// </summary>
    internal class CircularByteVectorValues : ByteVectorValues
    {
        private readonly int size;
        private readonly float[] value;
        private readonly byte[] bValue;
        internal int doc = -1;
        internal CircularByteVectorValues(int size)
        {
            this.size = size;
            value = new float[2];
            bValue = new byte[2];
        }

        public override CircularByteVectorValues Copy()
        {
            return new CircularByteVectorValues(size);
        }

        public override int Dimension()
        {
            return 2;
        }

        public override int Size()
        {
            return size;
        }

        public virtual byte[] VectorValue()
        {
            return VectorValue(doc);
        }

        public virtual int DocID()
        {
            return doc;
        }

        public virtual int NextDoc()
        {
            return Advance(doc + 1);
        }

        public virtual int Advance(int target)
        {
            if (target >= 0 && target < size)
            {
                doc = target;
            }
            else
            {
                doc = NO_MORE_DOCS;
            }

            return doc;
        }

        public override byte[] VectorValue(int ord)
        {
            UnitVector2d(ord / (double)(size), value);
            for (int i = 0; i < value.Length; i++)
            {
                bValue[i] = (byte)(int)((value[i] * 127));
            }

            return bValue;
        }

        public override VectorScorer Scorer(byte[] target)
        {
            throw new NotSupportedException();
        }
    }

    private static float[] UnitVector2d(double piRadians)
    {
        return UnitVector2d(piRadians, new float[2]);
    }

    private static float[] UnitVector2d(double piRadians, float[] value)
    {
        value[0] = (float)(Math.Cos(Math.PI * piRadians));
        value[1] = (float)(Math.Sin(Math.PI * piRadians));
        return value;
    }

    private HashSet<int> GetNeighborNodes(HnswGraph g)
    {
        HashSet<int> neighbors = new HashSet<int>();
        for (int n = g.NextNeighbor(); n != NO_MORE_DOCS; n = g.NextNeighbor())
        {
            neighbors.Add(n);
        }

        return neighbors;
    }

    internal virtual void AssertVectorsEqual(KnnVectorValues u, KnnVectorValues v)
    {
        int uDoc, vDoc;
        AssertEquals(u.Size(), v.Size());
        for (int ord = 0; ord < u.Size(); ord++)
        {
            uDoc = u.OrdToDoc(ord);
            vDoc = v.OrdToDoc(ord);
            AssertEquals(uDoc, vDoc);
            AssertNotEquals(NO_MORE_DOCS, uDoc);
            switch (GetVectorEncoding())
            {
                case BYTE:
                    AssertArrayEquals("vectors do not match for doc=" + uDoc, (byte[])(object)(VectorValue(u, ord)), (byte[])(object)(VectorValue(v, ord)));
                    break;
                case FLOAT16:
                    AssertArrayEquals("vectors do not match for doc=" + uDoc, (short[])(object)VectorValue(u, ord), (short[])(object)VectorValue(v, ord));
                    break;
                case FLOAT32:
                    AssertArrayEquals("vectors do not match for doc=" + uDoc, (float[])(object)(VectorValue(u, ord)), (float[])(object)(VectorValue(v, ord)), 0.0001F);
                    break;
                default:
                    throw new ArgumentException("unknown vector encoding: " + GetVectorEncoding());
                    break;
            }
        }
    }

    internal static float[][] CreateRandomFloatVectors(int size, int dimension, Random random)
    {
        float[][] vectors = new float[size][];
        for (int offset = 0; offset < size; offset++)
        {
            vectors[offset] = RandomVector(random, dimension);
        }

        return vectors;
    }

    internal static short[][] CreateRandomFloat16Vectors(int size, int dimension, Random random)
    {
        short[][] vectors = new short[size][];
        for (int offset = 0; offset < size; offset++)
        {
            vectors[offset] = RandomFloat16Vector(random, dimension);
        }

        return vectors;
    }

    internal static byte[][] CreateRandomByteVectors(int size, int dimension, Random random)
    {
        byte[][] vectors = new byte[size][];
        for (int offset = 0; offset < size; offset++)
        {
            vectors[offset] = RandomVector8(random, dimension);
        }

        return vectors;
    }

    /// <summary>
    /// Generate a random bitset where before startIndex all bits are set, and after startIndex each
    /// entry has a 2/3 probability of being set.
    /// </summary>
    private static Bits CreateRandomAcceptOrds(int startIndex, int length)
    {
        FixedBitSet bits = new FixedBitSet(length);
        // all bits are set before startIndex
        for (int i = 0; i < startIndex; i++)
        {
            bits.Set(i);
        }

        // after startIndex, bits are set with 2/3 probability
        for (int i = startIndex; i < bits.Length(); i++)
        {
            if (Random().NextFloat() < 0.667F)
            {
                bits.Set(i);
            }
        }

        return bits;
    }

    internal static float[] RandomVector(Random random, int dim)
    {
        float[] vec = new float[dim];
        for (int i = 0; i < dim; i++)
        {
            vec[i] = random.NextFloat();
            if (random.NextBoolean())
            {
                vec[i] = -vec[i];
            }
        }

        VectorUtil.L2normalize(vec);
        return vec;
    }

    internal static short[] RandomFloat16Vector(Random random, int dim)
    {
        float[] vec = RandomVector(random, dim);
        short[] v = new short[vec.Length];
        for (int i = 0; i < dim; i++)
        {
            v[i] = FloatUtils.FloatToFloat16(vec[i]);
        }

        return v;
    }

    internal static byte[] RandomVector8(Random random, int dim)
    {
        float[] fvec = RandomVector(random, dim);
        byte[] bvec = new byte[dim];
        for (int i = 0; i < dim; i++)
        {
            bvec[i] = (byte)(int)((fvec[i] * 127));
        }

        return bvec;
    }

    internal static string PrettyPrint(HnswGraph hnsw)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append(hnsw);
        sb.Append("\n");
        try
        {
            for (int level = 0; level < hnsw.NumLevels(); level++)
            {
                sb.Append("# Level ").Append(level).Append("\n");
                Lucene.Util.Hnsw.HnswGraph.NodesIterator it = hnsw.GetNodesOnLevel(level);
                while (it.HasNext())
                {
                    int node = it.NextInt();
                    sb.Append("  ").Append(node).Append(" -> ");
                    hnsw.Seek(level, node);
                    while (true)
                    {
                        int neighbor = hnsw.NextNeighbor();
                        if (neighbor == NO_MORE_DOCS)
                        {
                            break;
                        }

                        sb.Append(" ").Append(neighbor);
                    }

                    sb.Append("\n");
                }
            }
        }
        catch (System.IO.IOException e)
        {
            throw new Exception(nameof(IOException), e);
        }

        return sb.ToString();
    }

    private class DelegateHnswGraph : HnswGraph
    {
        internal readonly HnswGraph @delegate;
        internal DelegateHnswGraph(HnswGraph @delegate)
        {
            this.@delegate = @delegate;
        }

        public override void Seek(int level, int target)
        {
            @delegate.Seek(level, target);
        }

        public override int Size()
        {
            return @delegate.Size();
        }

        public override int NextNeighbor()
        {
            return @delegate.NextNeighbor();
        }

        public override int NumLevels()
        {
            return @delegate.NumLevels();
        }

        public override int EntryNode()
        {
            return @delegate.EntryNode();
        }

        public override int NeighborCount()
        {
            return @delegate.NeighborCount();
        }

        public override int MaxConn()
        {
            return @delegate.MaxConn();
        }

        public override Lucene.Util.Hnsw.HnswGraph.NodesIterator GetNodesOnLevel(int level)
        {
            return @delegate.GetNodesOnLevel(level);
        }
    }
}
