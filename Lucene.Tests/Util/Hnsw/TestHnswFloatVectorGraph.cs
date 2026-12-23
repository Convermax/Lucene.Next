using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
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

            // copyGraphStructure polls the abort check exactly once per source node across every level.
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
