using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Perfield;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Util.Hnsw;
public class HnswTestUtil
{
    /// <summary>
    /// Returns true iff level 0 of the graph is fully connected - that is every node is reachable from
    /// any entry point.
    /// </summary>
    public static bool IsFullyConnected(HnswGraph knnValues)
    {
        return ComponentSizes(knnValues).Count < 2;
    }

    /// <summary>
    /// Returns the sizes of the distinct graph components on level 0. If the graph is fully-connected
    /// there will only be a single component. If the graph is empty, the returned list will be empty.
    /// </summary>
    public static IList<int> ComponentSizes(HnswGraph hnsw)
    {
        IList<int> sizes = new List();
        FixedBitSet connectedNodes = new FixedBitSet(hnsw.Count);
        int total = 0;
        while (total < connectedNodes.Length())
        {
            int componentSize = TraverseConnectedNodes(hnsw, connectedNodes);
            sizes.Add(componentSize);
            total += componentSize;
        }

        return sizes;
    }

    // connectedNodes bitset
    private static int TraverseConnectedNodes(HnswGraph hnswGraph, FixedBitSet connectedNodes)
    {
        // Start at entry point and search all nodes on this level
        int entryPoint = NextClearBit(connectedNodes, 0);
        if (entryPoint == NO_MORE_DOCS)
        {
            return 0;
        }

        Deque<int> stack = new ArrayDeque();
        stack.Push(entryPoint);
        int count = 0;
        while (!stack.IsEmpty())
        {
            int node = stack.Pop();
            if (connectedNodes[node])
            {
                continue;
            }

            count++;
            connectedNodes.Set(node);
            hnswGraph.Seek(0, node);
            int friendOrd;
            while ((friendOrd = hnswGraph.NextNeighbor()) != NO_MORE_DOCS)
            {
                stack.Push(friendOrd);
            }
        }

        return count;
    }

    private static int NextClearBit(FixedBitSet bits, int index)
    {
        // Does not depend on the ghost bits being clear!
        long[] barray = bits.GetBits();
        int i = index >> 6;
        // skip all the bits to the right of index
        long word = ~(barray[i] >> index);
        if (word != 0)
        {
            return index + Long.NumberOfTrailingZeros(word);
        }

        while (++i < barray.Length)
        {
            word = ~barray[i];
            if (word != 0)
            {
                int next = (i << 6) + Long.NumberOfTrailingZeros(word);
                if (next >= bits.Length())
                {
                    return NO_MORE_DOCS;
                }
                else
                {
                    return next;
                }
            }
        }

        return NO_MORE_DOCS;
    }

    public static bool GraphIsConnected(IndexReader reader, string vectorField)
    {
        foreach (LeafReaderContext ctx in reader.Leaves())
        {
            CodecReader codecReader = (CodecReader)(FilterLeafReader.Unwrap(ctx.Reader()));
            HnswGraph graph = ((HnswGraphProvider)(((PerFieldKnnVectorsFormat.FieldsReader)(codecReader.GetVectorReader())).GetFieldReader(vectorField))).GetGraph(vectorField);
            if (IsFullyConnected(graph) == false)
            {
                return false;
            }
        }

        return true;
    }
}