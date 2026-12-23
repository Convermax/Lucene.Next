using static Lucene.Search.DocIdSetIterator;
using Lucene.Internal.Hppc;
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
public class UpdateGraphsUtils
{
    /// <summary>
    /// Find nodes in the graph that best cover the graph. This is reminiscent of an edge cover
    /// problem. Here rather than choosing edges we pick nodes and increment a count at their
    /// neighbours.
    /// </summary>
    /// <returns>a set of nodes that best cover the graph</returns>
    public static IntHashSet ComputeJoinSet(HnswGraph graph)
    {
        // coverage for the current node
        int k;
        int size = graph.Size();
        TernaryLongHeap heap = new TernaryLongHeap(size);
        IntHashSet j = new IntHashSet();
        bool[] stale = new bool[size];
        short[] counts = new short[size];
        long gExit = 0L;
        for (int v = 0; v < size; v++)
        {
            graph.Seek(0, v);
            int degree = graph.NeighborCount();
            k = Coverage(degree);
            gExit += k;
            int gain = k + degree;
            heap.Push(Encode(gain, v));
        }

        long gTot = 0L;
        while (gTot < gExit && heap.Size() > 0)
        {
            long el = heap.Pop();
            int gain = DecodeValue1(el);
            int v = DecodeValue2(el);
            graph.Seek(0, v);
            int degree = graph.NeighborCount();
            int[] ns = new int[degree];
            int i = 0;
            for (int u = graph.NextNeighbor(); u != NO_MORE_DOCS; u = graph.NextNeighbor())
            {
                ns[i++] = u;
            }

            k = Coverage(degree);
            if (stale[v])
            {
                // if stale, recalculate gain
                int newGain = Math.Max(0, k - counts[v]);
                foreach (int u in ns)
                {
                    if (counts[u] < k && j.Contains(u) == false)
                    {
                        newGain += 1;
                    }
                }

                if (newGain > 0)
                {
                    heap.Push(Encode(newGain, v));
                    stale[v] = false;
                }
            }
            else
            {
                j.Add(v);
                gTot += gain;
                bool markNeighboursStale = counts[v] < k;
                foreach (int u in ns)
                {
                    if (markNeighboursStale)
                    {
                        stale[u] = true;
                    }

                    if (counts[u] < (k - 1))
                    {
                        // make neighbours of u stale
                        graph.Seek(0, u);
                        for (int uu = graph.NextNeighbor(); uu != NO_MORE_DOCS; uu = graph.NextNeighbor())
                        {
                            stale[uu] = true;
                        }
                    }

                    counts[u] += 1;
                }
            }
        }

        return j;
    }

    /// <summary>
    /// How many times a node needs to be covered by the nodes of the join set before we consider it
    /// covered.
    ///
    /// <p>A node's neighbours are the only nodes that can cover it, so a node can never be covered
    /// more than {@code degree} times. Requesting a bigger coverage than that would make the coverage
    /// unsatisfiable, and the node would be forced to join the join set itself. This happens on
    /// degenerate graphs (e.g. hub-and-spoke shapes produced by highly duplicated or low dimensional
    /// vectors) where most of the nodes have a degree of 1: without clamping, every leaf ends up in
    /// the join set, and the join set degenerates to the whole graph.
    /// </summary>
    private static int Coverage(int degree)
    {
        int k = degree < 9 ? 2 : MathUtils.CeilDiv(degree, 4);
        return Math.Min(k, degree);
    }

    private static long Encode(int value1, int value2)
    {
        return (((long)(-value1)) << 32) | (value2 & 0xFFFFFFFFL);
    }

    private static int DecodeValue1(long encoded)
    {
        return (int)(-(encoded >> 32));
    }

    private static int DecodeValue2(long encoded)
    {
        return (int)((encoded & 0xFFFFFFFFL));
    }
}
