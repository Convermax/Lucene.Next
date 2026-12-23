using static Lucene.Search.DocIdSetIterator;
using static Lucene.Tests.Util.RamUsageTester;
using Lucene.Codecs.Hnsw;
using Lucene.Codecs.Lucene99;
using Lucene.Document;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Search.Knn;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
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
using static Lucene.Index.VectorEncoding;
using static System.RandomizedTest;

namespace Lucene.Util.Hnsw;
public class TestFilteredHnswGraphSearcher : LuceneTestCase
{
    public virtual void TestExploresStrictlyCompetitiveBoundaryCandidate()
    {
        OnHeapHnswGraph graph = new OnHeapHnswGraph(2, 4);
        for (int node = 0; node < 4; node++)
        {
            graph.AddNode(0, node);
        }

        AssertTrue(graph.TrySetNewEntryNode(0, 0));
        graph.GetNeighbors(0, 0).AddInOrder(1, 1F);

        float entryScore = 0.5F;
        float betterScore = MathUtils.NextUp(entryScore);
        float[] scores = new[] { entryScore, betterScore, 0.1F, 0.1F };
        RandomVectorScorer scorer = new AnonymousRandomVectorScorer(scores);

        FixedBitSet acceptOrds = new FixedBitSet(4);
        acceptOrds.Set(0);
        acceptOrds.Set(1);
        KnnCollector collector = new TopKnnCollector(1, int.MaxValue, KnnSearchStrategy.Hnsw.DEFAULT);

        FilteredHnswGraphSearcher.Create(collector.K(), graph, 2, acceptOrds).Search(collector, scorer, graph, acceptOrds);

        TopDocs results = collector.TopDocs();
        AssertEquals(1, results.scoreDocs.Length);
        AssertEquals(1, results.scoreDocs[0].doc);
        AssertEquals(betterScore, results.scoreDocs[0].score, 0F);
    }

    private sealed class AnonymousRandomVectorScorer(float[] scores) : RandomVectorScorer
    {
        public float Score(int node)
        {
            return scores[node];
        }

        public int MaxOrd()
        {
            return scores.Length;
        }
    }

    public virtual void TestAllTiedScoresBoundedVisitation()
    {
        OnHeapHnswGraph graph = new OnHeapHnswGraph(2, 6);
        for (int node = 0; node < 6; node++)
        {
            graph.AddNode(0, node);
        }

        AssertTrue(graph.TrySetNewEntryNode(0, 0));
        for (int node = 0; node < 5; node++)
        {
            graph.GetNeighbors(0, node).AddInOrder(node + 1, 1F);
        }

        RandomVectorScorer scorer = new AnonymousRandomVectorScorer1();

        FixedBitSet acceptOrds = new FixedBitSet(6);
        for (int node = 0; node < 4; node++)
        {
            acceptOrds.Set(node);
        }

        KnnCollector collector = new TopKnnCollector(1, int.MaxValue, KnnSearchStrategy.Hnsw.DEFAULT);

        FilteredHnswGraphSearcher.Create(collector.K(), graph, 4, acceptOrds).Search(collector, scorer, graph, acceptOrds);

        // One candidate tied with the current minimum may be explored, then the search must stop
        // instead of walking the rest of the equal-scored chain.
        AssertEquals(2, collector.VisitedCount());
        TopDocs results = collector.TopDocs();
        AssertEquals(1, results.scoreDocs.Length);
        AssertEquals(0, results.scoreDocs[0].doc);
        AssertEquals(0.5F, results.scoreDocs[0].score, 0F);
    }

    private sealed class AnonymousRandomVectorScorer1() : RandomVectorScorer
    {
        public float Score(int node)
        {
            return 0.5F;
        }

        public int MaxOrd()
        {
            return 6;
        }
    }
}
