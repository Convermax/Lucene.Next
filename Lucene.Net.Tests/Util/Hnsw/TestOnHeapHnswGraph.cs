using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Util.Hnsw;
public class TestOnHeapHnswGraph : LuceneTestCase
{
    /* assert exception will be thrown when we add out of bound node to a fixed size graph */
    public virtual void TestNoGrowth()
    {
        OnHeapHnswGraph graph = new OnHeapHnswGraph(10, 100);
        ExpectThrows(typeof(InvalidOperationException), (() => graph.AddNode(1, 100)));
    }

    /* AssertionError will be thrown if we add a node not from top most level,
     (likely NPE will be thrown in prod) */
    public virtual void TestAddLevelOutOfOrder()
    {
        OnHeapHnswGraph graph = new OnHeapHnswGraph(10, -1);
        graph.AddNode(0, 0);
        ExpectThrows(typeof(InvalidOperationException), (() => graph.AddNode(1, 0)));
    }

    /* assert exception will be thrown when we call getNodeOnLevel for an incomplete graph */
    public virtual void TestIncompleteGraphThrow()
    {
        OnHeapHnswGraph graph = new OnHeapHnswGraph(10, -1);
        graph.AddNode(1, 0);
        graph.AddNode(0, 0);
        AssertEquals(1, graph.GetNodesOnLevel(1).Count);
        graph.AddNode(0, 5);
        ExpectThrows(typeof(InvalidOperationException), (() => graph.GetNodesOnLevel(0)));
    }

    public virtual void TestGraphGrowth()
    {
        OnHeapHnswGraph graph = new OnHeapHnswGraph(10, -1);
        IList<IList<int>> levelToNodes = new List();
        int maxLevel = 5;
        for (int i = 0; i < maxLevel; i++)
        {
            levelToNodes.Add(new List());
        }

        for (int i = 0; i < 101; i++)
        {
            int level = Random().NextInt(maxLevel);
            for (int l = level; l >= 0; l--)
            {
                graph.AddNode(l, i);
                graph.TrySetNewEntryNode(i, l);
                if (l > graph.NumLevels() - 1)
                {
                    graph.TryPromoteNewEntryNode(i, l, graph.NumLevels() - 1);
                }

                levelToNodes[l].Add(i);
            }
        }

        AssertGraphEquals(graph, levelToNodes);
    }

    public virtual void TestGraphBuildOutOfOrder()
    {
        OnHeapHnswGraph graph = new OnHeapHnswGraph(10, -1);
        IList<IList<int>> levelToNodes = new List();
        int maxLevel = 5;
        int numNodes = 100;
        for (int i = 0; i < maxLevel; i++)
        {
            levelToNodes.Add(new List());
        }

        int[] insertions = new int[numNodes];
        for (int i = 0; i < numNodes; i++)
        {
            insertions[i] = i;
        }

        // shuffle the insertion order
        for (int i = 0; i < 40; i++)
        {
            int pos1 = Random().NextInt(numNodes);
            int pos2 = Random().NextInt(numNodes);
            int tmp = insertions[pos1];
            insertions[pos1] = insertions[pos2];
            insertions[pos2] = tmp;
        }

        foreach (int i in insertions)
        {
            int level = Random().NextInt(maxLevel);
            for (int l = level; l >= 0; l--)
            {
                graph.AddNode(l, i);
                graph.TrySetNewEntryNode(i, l);
                if (l > graph.NumLevels() - 1)
                {
                    graph.TryPromoteNewEntryNode(i, l, graph.NumLevels() - 1);
                }

                levelToNodes[l].Add(i);
            }
        }

        for (int i = 0; i < maxLevel; i++)
        {
            levelToNodes[i].Sort(@int.Compare());
        }

        AssertGraphEquals(graph, levelToNodes);
    }

    private static void AssertGraphEquals(OnHeapHnswGraph graph, IList<IList<int>> levelToNodes)
    {
        for (int l = 0; l < graph.NumLevels(); l++)
        {
            HnswGraph.NodesIterator nodesIterator = graph.GetNodesOnLevel(l);
            AssertEquals(levelToNodes[l].Count, nodesIterator.Count);
            int idx = 0;
            while (nodesIterator.HasNext())
            {
                AssertEquals(levelToNodes[l][idx++], nodesIterator.Next());
            }
        }
    }
}