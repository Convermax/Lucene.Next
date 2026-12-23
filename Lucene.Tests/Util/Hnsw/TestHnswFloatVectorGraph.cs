using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using Lucene.Codecs;
using Lucene.Codecs.Lucene99;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Util.Hnsw;
public class TestHnswFloatVectorGraph : HnswGraphTestCase<float[]>
{
    private static readonly string ID_FIELD = "id";

    public TestHnswFloatVectorGraph()
    {
        similarityFunction = RandomizedTest.RandomFrom(Enum.GetValues<VectorSimilarityFunction>());
    }

    internal override VectorEncoding GetVectorEncoding()
    {
        return VectorEncoding.FLOAT32;
    }

    internal override Query KnnQuery(string field, float[] vector, int k)
    {
        return new KnnFloatVectorQuery(field, vector, k);
    }

    internal override float[] RandomVector(int dim)
    {
        return RandomVector(Random(), dim);
    }

    internal override MockVectorValues VectorValues(int size, int dimension)
    {
        return MockVectorValues.FromValues(CreateRandomFloatVectors(size, dimension, Random()));
    }

    internal override MockVectorValues VectorValues(float[][] values)
    {
        return MockVectorValues.FromValues(values);
    }

    public virtual void TestReconnectsNodeDecayedBelowFloorDuringMerge()
    {
        // Pin vectors, both graph seeds, and similarity so the merged graph is identical every run.
        long savedRandSeed = HnswGraphBuilder.randSeed;
        try
        {
            HnswGraphBuilder.randSeed = 42;
            similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
            int M = 16;
            int beamWidth = 100;
            int size = 128;
            int dim = 16;
            MockVectorValues vectors = MockVectorValues.FromValues(CreateRandomFloatVectors(size, dim, new Random(42)));
            RandomVectorScorerSupplier supplier = BuildScorerSupplier(vectors);
            OnHeapHnswGraph graph = HnswGraphBuilder.Create(supplier, M, beamWidth, 42).Build(size);

            int entry = graph.EntryNode();
            int target = entry == 0 ? 1 : 0;

            // Degree 10, below the floor (0.5 * 2M = 16). Deleting one neighbor leaves 9: too small a
            // loss for the per-merge check, but below the floor, so only the cumulative check flags it.
            int degreeBefore = 10;
            NeighborArray targetNeighbors = graph.GetNeighbors(0, target);
            targetNeighbors.Clear();
            for (int node = 0, added = 0; added < degreeBefore; node++)
            {
                if (node != target && node != entry)
                {
                    targetNeighbors.AddOutOfOrder(node, float.NaN);
                    added++;
                }
            }

            int deleted = targetNeighbors.Nodes()[0];
            int[] newOrdMap = new int[size];
            for (int i = 0; i < size; i++)
            {
                newOrdMap[i] = i;
            }

            newOrdMap[deleted] = -1;

            OnHeapHnswGraph merged = InitializedHnswGraphBuilder.InitGraph(graph, newOrdMap, size, beamWidth, supplier);

            // Old per-merge-only check leaves the target at 9; the cumulative check reconnects it.
            AssertTrue("target below the cumulative floor should be reconnected during merge", merged.GetNeighbors(0, target).Size() >= degreeBefore);
        }
        finally
        {
            HnswGraphBuilder.randSeed = savedRandSeed;
        }
    }

    /// <summary>
    /// A cancelled merge must be able to abort HNSW graph construction during the graph-join
    /// initialization and disconnected-node repair phases, not only during the subsequent incremental
    /// node insertion.
    /// </summary>
    public virtual void TestAbortCheckInterruptsGraphInitAndRepair()
    {
        // Pin vectors, both graph seeds, and similarity so the merged graph is identical every run.
        long savedRandSeed = HnswGraphBuilder.randSeed;
        try
        {
            HnswGraphBuilder.randSeed = 42;
            similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
            int M = 16;
            int beamWidth = 100;
            int size = 256;
            int dim = 16;
            MockVectorValues vectors = MockVectorValues.FromValues(CreateRandomFloatVectors(size, dim, new Random(42)));
            RandomVectorScorerSupplier supplier = BuildScorerSupplier(vectors);
            OnHeapHnswGraph graph = HnswGraphBuilder.Create(supplier, M, beamWidth, 42).Build(size);

            // Delete every other document (never the entry node) so the merge takes the graph-join path
            // with deletes: many survivors lose neighbors and get repaired by fixDisconnectedNodes.
            int entry = graph.EntryNode();
            int[] newOrdMap = new int[size];
            for (int i = 0; i < size; i++)
            {
                newOrdMap[i] = (i == entry || (i & 1) == 0) ? i : -1;
            }

            // copyAndPruneGraphStructure polls the abort check exactly once per source node across every
            // level.
            int copyLoopChecks = 0;
            for (int level = 0; level < graph.NumLevels(); level++)
            {
                copyLoopChecks += graph.GetNodesOnLevel(level).Size();
            }

            // Test that aborting on the very first check stops the graph initialization immediately
            IORunnable abortImmediately = () =>
            {
                throw new MergePolicy.MergeAbortedException("aborted before init");
            };
            ExpectThrows<MergePolicy.MergeAbortedException>(typeof(MergePolicy.MergeAbortedException), () => InitializedHnswGraphBuilder.InitGraph(graph, newOrdMap, size, beamWidth, supplier, abortImmediately));

            // Test that aborting during repair stops the graph initialization immediately
            AtomicInt32 checksUntilAbort = new AtomicInt32(copyLoopChecks + 1);
            IORunnable abortDuringRepair = () =>
            {
                if (checksUntilAbort.DecrementAndGet() == 0)
                {
                    throw new MergePolicy.MergeAbortedException("aborted mid-repair");
                }
            };
            ExpectThrows<MergePolicy.MergeAbortedException>(typeof(MergePolicy.MergeAbortedException), () => InitializedHnswGraphBuilder.InitGraph(graph, newOrdMap, size, beamWidth, supplier, abortDuringRepair));

            // Test that the graph can be correctly initialized
            OnHeapHnswGraph merged = InitializedHnswGraphBuilder.InitGraph(graph, newOrdMap, size, beamWidth, supplier, null);
            AssertNotNull(merged);
        }
        finally
        {
            HnswGraphBuilder.randSeed = savedRandSeed;
        }
    }

    /// <summary>
    /// With a single worker, {@link HnswConcurrentMergeBuilder}'s locked repair branch (non-null
    /// {@code hnswLock}) must produce the same graph as the serial {@link
    /// InitializedHnswGraphBuilder#initGraph} path (null {@code hnswLock}). Copy, repair and the
    /// seeded rebalance are all deterministic, and one worker repairs in the same order as the serial
    /// loop, so every level must match.
    /// </summary>
    public virtual void TestSingleWorkerRepairMatchesSerial()
    {
        long savedRandSeed = HnswGraphBuilder.randSeed;
        ExecutorService exec = Executors.NewFixedThreadPool(1, new NamedThreadFactory("hnswRepair1"));
        try
        {
            HnswGraphBuilder.randSeed = 42;
            similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
            int M = 16;
            int beamWidth = 100;
            int size = 512;
            int dim = 16;
            MockVectorValues vectors = MockVectorValues.FromValues(CreateRandomFloatVectors(size, dim, new Random(42)));
            RandomVectorScorerSupplier supplier = BuildScorerSupplier(vectors);
            OnHeapHnswGraph @base = HnswGraphBuilder.Create(supplier, M, beamWidth, 42).Build(size);

            // Delete ~33%, compacting survivors into a dense ordinal space so the merged graph has no
            // holes. pruneGraph is called directly here, so the merger's reuse threshold does not apply.
            int[] newOrdMap = new int[size];
            int liveCount = 0;
            for (int old = 0; old < size; old++)
            {
                newOrdMap[old] = (old % 3 == 1) ? -1 : liveCount++;
            }

            OnHeapHnswGraph serial = InitializedHnswGraphBuilder.InitGraph(@base, newOrdMap, liveCount, beamWidth, supplier);

            InitializedHnswGraphBuilder.PrunedGraph prunedGraph = InitializedHnswGraphBuilder.PruneGraph(supplier, beamWidth, @base, newOrdMap, liveCount, null);
            AssertTrue("deletes must trigger repair for this test to be meaningful", prunedGraph.hasDeletes);
            IntsRef flaggedAtLevel0 = prunedGraph.disconnectedNodesByLevel[0];
            AssertNotNull("level 0 must have flagged nodes", flaggedAtLevel0);
            AssertTrue("level 0 must have flagged nodes, else the equality is vacuous", flaggedAtLevel0.length > 0);
            FixedBitSet initialized = new FixedBitSet(liveCount);
            initialized.Set(0, liveCount); // all live nodes pre-populated; no extra inserts in build()
            HnswConcurrentMergeBuilder builder = new HnswConcurrentMergeBuilder(new TaskExecutor(exec), 1, supplier, beamWidth, prunedGraph.Graph(), initialized, prunedGraph);
            builder.Build(liveCount);
            OnHeapHnswGraph concurrent = builder.GetCompletedGraph();

            AssertEquals(serial.Size(), concurrent.Size());
            AssertEquals(serial.NumLevels(), concurrent.NumLevels());
            AssertEquals(serial.EntryNode(), concurrent.EntryNode());
            for (int level = 0; level < serial.NumLevels(); level++)
            {
                for (int node = 0; node < liveCount; node++)
                {
                    AssertEquals("node existence differs at level " + level + " for node " + node, serial.NodeExistAtLevel(level, node), concurrent.NodeExistAtLevel(level, node));
                    if (serial.NodeExistAtLevel(level, node))
                    {
                        AssertEquals("neighbors differ at level " + level + " for node " + node, SortedNeighbors(serial, level, node), SortedNeighbors(concurrent, level, node));
                    }
                }
            }
        }
        finally
        {
            exec.ShutdownNow();
            HnswGraphBuilder.randSeed = savedRandSeed;
        }
    }

    /// <summary>
    /// Multi-worker repair must be thread-safe and correct: no exception or deadlock, the merged graph
    /// has the right size and a single rooted level-0 component, and every flagged node is repaired
    /// (gains at least one neighbor and never drops below its pre-repair degree). The graph data is
    /// pinned so the flagged set is deterministic; the real thread pool supplies the interleaving that
    /// {@code -Ptests.dups} stresses. Assertions are floors/invariants only, never full-graph
    /// equality.
    /// </summary>
    public virtual void TestConcurrentRepairIsThreadSafeAndRepairsFlaggedNodes()
    {
        long savedRandSeed = HnswGraphBuilder.randSeed;
        ExecutorService exec = Executors.NewFixedThreadPool(2, new NamedThreadFactory("hnswRepair2"));
        try
        {
            HnswGraphBuilder.randSeed = 42;
            similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
            int M = 16;
            int beamWidth = 100;
            int size = 512;
            int dim = 16;
            MockVectorValues vectors = MockVectorValues.FromValues(CreateRandomFloatVectors(size, dim, new Random(42)));
            RandomVectorScorerSupplier supplier = BuildScorerSupplier(vectors);
            OnHeapHnswGraph @base = HnswGraphBuilder.Create(supplier, M, beamWidth, 42).Build(size);

            int[] newOrdMap = new int[size];
            int liveCount = 0;
            for (int old = 0; old < size; old++)
            {
                newOrdMap[old] = (old % 3 == 1) ? -1 : liveCount++; // ~33% deleted
            }

            InitializedHnswGraphBuilder.PrunedGraph prunedGraph = InitializedHnswGraphBuilder.PruneGraph(supplier, beamWidth, @base, newOrdMap, liveCount, null);
            AssertTrue("deletes must trigger repair", prunedGraph.hasDeletes);

            // Snapshot the flagged nodes and their pre-repair degrees, and confirm repair partitions
            // across >= 2 levels so the top-down per-level barrier is actually exercised.
            IntsRef[] flaggedByLevel = prunedGraph.disconnectedNodesByLevel;
            IList<int[]> flaggedBefore = new List<int[]>(); // {level, node, degreeBeforeRepair}
            int levelsWithFlags = 0;
            for (int level = 0; level < flaggedByLevel.Length; level++)
            {
                IntsRef nodesAtLevel = flaggedByLevel[level];
                if (nodesAtLevel == null)
                {
                    continue;
                }

                levelsWithFlags++;
                for (int i = nodesAtLevel.offset; i < nodesAtLevel.offset + nodesAtLevel.length; i++)
                {
                    int node = nodesAtLevel.ints[i];
                    flaggedBefore.Add(new int[] { level, node, prunedGraph.Graph().GetNeighbors(level, node).Size() });
                }
            }

            AssertTrue("expected flagged nodes on >= 2 levels, got " + levelsWithFlags, levelsWithFlags >= 2);
            AssertFalse("expected some flagged nodes", flaggedBefore.IsEmpty());
            int maxFlaggedOnAnyLevel = 0;
            foreach (IntsRef nodesAtLevel in flaggedByLevel)
            {
                if (nodesAtLevel != null)
                {
                    maxFlaggedOnAnyLevel = Math.Max(maxFlaggedOnAnyLevel, nodesAtLevel.length);
                }
            }

            AssertTrue("need > 64 flagged nodes on some level to submit multiple same-level repair tasks, got " + maxFlaggedOnAnyLevel, maxFlaggedOnAnyLevel > 64);

            FixedBitSet initialized = new FixedBitSet(liveCount);
            initialized.Set(0, liveCount);
            HnswConcurrentMergeBuilder builder = new HnswConcurrentMergeBuilder(new TaskExecutor(exec), 2, supplier, beamWidth, prunedGraph.Graph(), initialized, prunedGraph);
            builder.Build(liveCount);
            OnHeapHnswGraph merged = builder.GetCompletedGraph();

            AssertEquals("merged graph should contain every live node", liveCount, merged.Size());
            // No isolated nodes: level 0 is a single rooted component after concurrent repair.
            AssertEquals("graph should be a single rooted component after repair", 1, HnswUtil.ComponentSizes(merged).Count);

            // Every flagged node gained >= 1 neighbor and never lost neighbors during repair.
            foreach (int[] fb in flaggedBefore)
            {
                int level = fb[0];
                int node = fb[1];
                int before = fb[2];
                int after = merged.GetNeighbors(level, node).Size();
                AssertTrue("flagged node " + node + " lost neighbors on level " + level + ": " + before + " -> " + after, after >= before);
                AssertTrue("flagged node " + node + " has no neighbors after repair on level " + level, after > 0);
            }
        }
        finally
        {
            exec.ShutdownNow();
            HnswGraphBuilder.randSeed = savedRandSeed;
        }
    }

    /// <summary>
    /// End-to-end: a real force-merge with 2 merge workers over an index whose largest segment carries
    /// deletes (below {@code IncrementalHnswGraphMerger.DELETE_PCT_THRESHOLD}, so its graph is reused
    /// as the merge base) drives {@link ConcurrentHnswMerger} through {@code pruneGraph} and the
    /// concurrent repair path. The merged graph must be sized correctly, rooted, and searchable.
    /// </summary>
    public virtual void TestConcurrentMergeReuseWithDeletesEndToEnd()
    {
        similarityFunction = RandomizedTest.RandomFrom(Enum.GetValues<VectorSimilarityFunction>());
        int M = 16;
        int beamWidth = 100;
        int dim = 16;
        string field = "vec";
        int baseSize = AtLeast(1200);
        int addSize = 300;
        int total = baseSize + addSize;
        MockVectorValues vectors = MockVectorValues.FromValues(CreateRandomFloatVectors(total, dim, Random()));
        ExecutorService mergeExec = Executors.NewFixedThreadPool(2, new NamedThreadFactory("hnsw-merge-worker"));
        try
        {
            using (Lucene.Store.Directory dir = NewDirectory())
            {
                MemoryStream infoBytes = new MemoryStream();
                Codec codec = TestUtil.AlwaysKnnVectorsFormat( /* 2 merge workers + always build a graph (tinySegmentsThreshold = 0) */ new Lucene99HnswVectorsFormat(M, beamWidth, 2, mergeExec, 0));
                // ingest with merging off, so the force-merge below sees exactly these two segments
                using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetCodec(codec).SetMergePolicy(NoMergePolicy.INSTANCE)))
                {
                    for (int i = 0; i < baseSize; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(KnnVectorField(field, vectors.VectorValue(i), similarityFunction));
                        doc.Add(new StringField(ID_FIELD, Convert.ToString(i), Lucene.Document.Field.Store.NO));
                        w.AddDocument(doc);
                    }

                    w.Flush(); // segment 1 = the base graph
                    for (int i = baseSize; i < total; i++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(KnnVectorField(field, vectors.VectorValue(i), similarityFunction));
                        doc.Add(new StringField(ID_FIELD, Convert.ToString(i), Lucene.Document.Field.Store.NO));
                        w.AddDocument(doc);
                    }

                    w.Flush(); // segment 2, deletion-free
                    // Delete under the merger's reuse threshold, so the base segment is still chosen as the
                    // reuse base, but carrying deletes so repair runs.
                    int deletePct = TestUtil.NextInt(Random(), 1, IncrementalHnswGraphMerger.DELETE_PCT_THRESHOLD - 1);
                    int toDelete = baseSize * deletePct / 100;
                    for (int d = 0; d < toDelete; d++)
                    {
                        w.DeleteDocuments(new Term(ID_FIELD, Convert.ToString(d)));
                    }

                    w.Commit();
                }

                using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig().SetCodec(codec).SetInfoStream(new PrintStreamInfoStream(new System.IO.StreamWriter(infoBytes, Encoding.UTF8).WithFlush()))))
                {
                    w.ForceMerge(1);
                }

                AssertTrue("expected the concurrent reuse+repair path to run", infoBytes.ToString(Encoding.UTF8).Contains("repaired reused graph"));
                using (IndexReader reader = DirectoryReader.Open(dir))
                {
                    int liveCount = reader.NumDocs();
                    AssertTrue("expected some docs to be deleted", liveCount < total);
                    foreach (LeafReaderContext ctx in reader.Leaves())
                    {
                        HnswGraph graph = ((Lucene99HnswVectorsReader)((CodecReader)ctx.Reader()).GetVectorReader().UnwrapReaderForField(field)).GetGraph(field);
                        AssertEquals(liveCount, graph.Size());
                        for (int node = 0; node < graph.Size(); node++)
                        {
                            graph.Seek(0, node);
                            AssertNotEquals("node " + node + " has no level-0 neighbors after repair", NO_MORE_DOCS, graph.NextNeighbor());
                        }
                    }

                    IndexSearcher searcher = NewSearcher(reader);
                    TopDocs td = searcher.Search(KnnQuery(field, RandomVector(dim), 10), 10);
                    AssertEquals("KNN search should return k results", 10, td.scoreDocs.Length);
                }
            }
        }
        finally
        {
            mergeExec.ShutdownNow();
        }
    }

    private static IList<int> SortedNeighbors(OnHeapHnswGraph graph, int level, int node)
    {
        NeighborArray arr = graph.GetNeighbors(level, node);
        IList<int> neighbors = new List<int>(arr.Size());
        int[] nodes = arr.Nodes();
        for (int i = 0; i < arr.Size(); i++)
        {
            neighbors.Add(nodes[i]);
        }

        Collections.Sort(neighbors);
        return neighbors;
    }

    internal override MockVectorValues VectorValues(LeafReader reader, string fieldName)
    {
        FloatVectorValues vectorValues = reader.GetFloatVectorValues(fieldName);
        float[][] vectors = new float[reader.MaxDoc()][];
        for (int i = 0; i < vectorValues.Size(); i++)
        {
            vectors[vectorValues.OrdToDoc(i)] = ArrayUtil.CopyOfSubArray(vectorValues.VectorValue(i), 0, vectorValues.Dimension());
        }

        return MockVectorValues.FromValues(vectors);
    }

    internal override MockVectorValues VectorValues(int size, int dimension, KnnVectorValues pregeneratedVectorValues, int pregeneratedOffset)
    {
        MockVectorValues pvv = (MockVectorValues)(pregeneratedVectorValues);
        float[][] vectors = new float[size][];
        float[][] randomVectors = CreateRandomFloatVectors(size - pvv.values.Length, dimension, Random());
        for (int i = 0; i < pregeneratedOffset; i++)
        {
            vectors[i] = randomVectors[i];
        }

        for (int currentOrd = 0; currentOrd < pvv.Size(); currentOrd++)
        {
            vectors[pregeneratedOffset + currentOrd] = pvv.values[currentOrd];
        }

        for (int i = pregeneratedOffset + pvv.values.Length; i < vectors.Length; i++)
        {
            vectors[i] = randomVectors[i - pvv.values.Length];
        }

        return MockVectorValues.FromValues(vectors);
    }

    internal override Lucene.Document.Field KnnVectorField(string name, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        return new KnnFloatVectorField(name, vector, similarityFunction);
    }

    internal override CircularFloatVectorValues CircularVectorValues(int nDoc)
    {
        return new CircularFloatVectorValues(nDoc);
    }

    internal override float[] GetTargetVector()
    {
        return new float[]
        {
            1F,
            0F
        };
    }

    public virtual void TestSearchWithSkewedAcceptOrds()
    {
        int nDoc = 1000;
        similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        FloatVectorValues vectors = CircularVectorValues(nDoc);
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 16, 100, Random().NextInt());
        OnHeapHnswGraph hnsw = builder.Build(vectors.Size());
        // Skip over half of the documents that are closest to the query vector
        FixedBitSet acceptOrds = new FixedBitSet(nDoc);
        for (int i = 500; i < nDoc; i++)
        {
            acceptOrds.Set(i);
        }

        KnnCollector nn = HnswGraphSearcher.Search(BuildScorer(vectors, GetTargetVector()), 10, hnsw, acceptOrds, int.MaxValue);
        TopDocs nodes = nn.TopDocs();
        AssertEquals("Number of found results is not equal to [10].", 10, nodes.scoreDocs.Length);
        int sum = 0;
        foreach (ScoreDoc node in nodes.scoreDocs)
        {
            AssertTrue("the results include a deleted document: " + node, acceptOrds[node.doc]);
            sum += node.doc;
        }

        // We still expect to get reasonable recall. The lowest non-skipped docIds
        // are closest to the query vector: sum(500,509) = 5045
        AssertTrue("sum(result docs)=" + sum, sum < 5100);
    }
}
