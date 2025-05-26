using Org.Apache.Lucene.Util;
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
public class NeighborArray
{
    private readonly bool scoresDescOrder;
    private int size;
    private readonly float[] scores;
    private readonly int[] nodes;
    private int sortedNodeSize;
    public NeighborArray(int maxSize, bool descOrder)
    {
        nodes = new int[maxSize];
        scores = new float[maxSize];
        this.scoresDescOrder = descOrder;
    }

    /// <summary>
    /// Add a new node to the NeighborArray. The new node must be worse than all previously stored
    /// nodes. This cannot be called after {@link #addOutOfOrder(int, float)}
    /// </summary>
    public virtual void AddInOrder(int newNode, float newScore)
    {
        if (!(size == sortedNodeSize))
            Debug.Fail("cannot call addInOrder after addOutOfOrder");
        if (size == nodes.Length)
        {
            throw new InvalidOperationException("No growth is allowed");
        }

        if (size > 0)
        {
            float previousScore = scores[size - 1];
            if (!(((scoresDescOrder && (previousScore >= newScore)) || (scoresDescOrder == false && (previousScore <= newScore)))))
                Debug.Fail("Nodes are added in the incorrect order! Comparing " + newScore + " to " + DummyArrays.ToString(ArrayUtil.CopyOfSubArray(scores, 0, size)));
        }

        nodes[size] = newNode;
        scores[size] = newScore;
        ++size;
        ++sortedNodeSize;
    }

    /// <summary>
    /// Add node and newScore but do not insert as sorted
    /// </summary>
    public virtual void AddOutOfOrder(int newNode, float newScore)
    {
        if (size == nodes.Length)
        {
            throw new InvalidOperationException("No growth is allowed");
        }

        scores[size] = newScore;
        nodes[size] = newNode;
        size++;
    }

    /// <summary>
    /// In addition to {@link #addOutOfOrder(int, float)}, this function will also remove the
    /// least-diverse node if the node array is full after insertion
    /// 
    /// <p>In multi-threading environment, this method need to be locked as it will be called by
    /// multiple threads while other add method is only supposed to be called by one thread.
    /// </summary>
    /// <param name = "nodeId">node Id of the owner of this NeighbourArray</param>
    public virtual void AddAndEnsureDiversity(int newNode, float newScore, int nodeId, RandomVectorScorerSupplier scorerSupplier)
    {
        AddOutOfOrder(newNode, newScore);
        if (size < nodes.Length)
        {
            return;
        }

        // we're oversize, need to do diversity check and pop out the least diverse neighbour
        RemoveIndex(FindWorstNonDiverse(nodeId, scorerSupplier));
        if (!(size == nodes.Length - 1))
            Debug.Fail("size==nodes.length-1");
    }

    /// <summary>
    /// Sort the array according to scores, and return the sorted indexes of previous unsorted nodes
    /// (unchecked nodes)
    /// </summary>
    /// <returns>indexes of newly sorted (unchecked) nodes, in ascending order, or null if the array is
    ///     already fully sorted</returns>
    internal virtual int[] Sort(RandomVectorScorer scorer)
    {
        if (size == sortedNodeSize)
        {
            // all nodes checked and sorted
            return null;
        }

        if (!(sortedNodeSize < size))
            Debug.Fail("sortedNodeSize<size");
        int[] uncheckedIndexes = new int[size - sortedNodeSize];
        int count = 0;
        while (sortedNodeSize != size)
        {
            // TODO: Instead of do an array copy on every insertion, I think we can do better here:
            //       Remember the insertion point of each unsorted node and insert them altogether
            //       We can save several array copy by doing that
            // sortedNodeSize is increased inside
            uncheckedIndexes[count] = InsertSortedInternal(scorer);
            for (int i = 0; i < count; i++)
            {
                if (uncheckedIndexes[i] >= uncheckedIndexes[count])
                {
                    // the previous inserted nodes has been shifted
                    uncheckedIndexes[i]++;
                }
            }

            count++;
        }

        DummyArrays.Sort(uncheckedIndexes);
        return uncheckedIndexes;
    }

    /// <summary>
    /// insert the first unsorted node into its sorted position
    /// </summary>
    private int InsertSortedInternal(RandomVectorScorer scorer)
    {
        if (!(sortedNodeSize < size))
            Debug.Fail("Call this method only when there's unsorted node");
        int tmpNode = nodes[sortedNodeSize];
        float tmpScore = scores[sortedNodeSize];
        if (Float.IsNaN(tmpScore))
        {
            tmpScore = scorer.Score(tmpNode);
        }

        int insertionPoint = scoresDescOrder ? DescSortFindRightMostInsertionPoint(tmpScore, sortedNodeSize) : AscSortFindRightMostInsertionPoint(tmpScore, sortedNodeSize);
        Array.Copy(nodes, insertionPoint, nodes, insertionPoint + 1, sortedNodeSize - insertionPoint);
        Array.Copy(scores, insertionPoint, scores, insertionPoint + 1, sortedNodeSize - insertionPoint);
        nodes[insertionPoint] = tmpNode;
        scores[insertionPoint] = tmpScore;
        ++sortedNodeSize;
        return insertionPoint;
    }

    /// <summary>
    /// This method is for test only.
    /// </summary>
    internal virtual void InsertSorted(int newNode, float newScore)
    {
        AddOutOfOrder(newNode, newScore);
        InsertSortedInternal(null);
    }

    public virtual int Size()
    {
        return size;
    }

    /// <summary>
    /// Direct access to the internal list of node ids; provided for efficient writing of the graph
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public virtual int[] Nodes()
    {
        return nodes;
    }

    public virtual float[] Scores()
    {
        return scores;
    }

    public virtual void Clear()
    {
        size = 0;
        sortedNodeSize = 0;
    }

    internal virtual void RemoveLast()
    {
        size--;
        sortedNodeSize = Math.Min(sortedNodeSize, size);
    }

    internal virtual void RemoveIndex(int idx)
    {
        if (idx == size - 1)
        {
            RemoveLast();
            return;
        }

        Array.Copy(nodes, idx + 1, nodes, idx, size - idx - 1);
        Array.Copy(scores, idx + 1, scores, idx, size - idx - 1);
        if (idx < sortedNodeSize)
        {
            sortedNodeSize--;
        }

        size--;
    }

    public override string ToString()
    {
        return "NeighborArray[" + size + "]";
    }

    private int AscSortFindRightMostInsertionPoint(float newScore, int bound)
    {
        int insertionPoint = DummyArrays.BinarySearch(scores, 0, bound, newScore);
        if (insertionPoint >= 0)
        {
            // find the right most position with the same score
            while ((insertionPoint < bound - 1) && (scores[insertionPoint + 1] == scores[insertionPoint]))
            {
                insertionPoint++;
            }

            insertionPoint++;
        }
        else
        {
            insertionPoint = -insertionPoint - 1;
        }

        return insertionPoint;
    }

    private int DescSortFindRightMostInsertionPoint(float newScore, int bound)
    {
        int start = 0;
        int end = bound - 1;
        while (start <= end)
        {
            int mid = (start + end) / 2;
            if (scores[mid] < newScore)
                end = mid - 1;
            else
                start = mid + 1;
        }

        return start;
    }

    /// <summary>
    /// Find first non-diverse neighbour among the list of neighbors starting from the most distant
    /// neighbours
    /// </summary>
    private int FindWorstNonDiverse(int nodeOrd, RandomVectorScorerSupplier scorerSupplier)
    {
        RandomVectorScorer scorer = scorerSupplier.Scorer(nodeOrd);
        int[] uncheckedIndexes = Sort(scorer);
        if (!(uncheckedIndexes != null))
            Debug.Fail("We will always have something unchecked");
        int uncheckedCursor = uncheckedIndexes.Length - 1;
        for (int i = size - 1; i > 0; i--)
        {
            if (uncheckedCursor < 0)
            {
                // no unchecked node left
                break;
            }

            if (IsWorstNonDiverse(i, uncheckedIndexes, uncheckedCursor, scorerSupplier))
            {
                return i;
            }

            if (i == uncheckedIndexes[uncheckedCursor])
            {
                uncheckedCursor--;
            }
        }

        return size - 1;
    }

    private bool IsWorstNonDiverse(int candidateIndex, int[] uncheckedIndexes, int uncheckedCursor, RandomVectorScorerSupplier scorerSupplier)
    {
        float minAcceptedSimilarity = scores[candidateIndex];
        RandomVectorScorer scorer = scorerSupplier.Scorer(nodes[candidateIndex]);
        if (candidateIndex == uncheckedIndexes[uncheckedCursor])
        {
            // the candidate itself is unchecked
            for (int i = candidateIndex - 1; i >= 0; i--)
            {
                float neighborSimilarity = scorer.Score(nodes[i]);
                // candidate node is too similar to node i given its score relative to the base node
                if (neighborSimilarity >= minAcceptedSimilarity)
                {
                    return true;
                }
            }
        }
        else
        {
            // else we just need to make sure candidate does not violate diversity with the (newly
            // inserted) unchecked nodes
            if (!(candidateIndex > uncheckedIndexes[uncheckedCursor]))
                Debug.Fail("candidateIndex>uncheckedIndexes[uncheckedCursor]");
            for (int i = uncheckedCursor; i >= 0; i--)
            {
                float neighborSimilarity = scorer.Score(nodes[uncheckedIndexes[i]]);
                // candidate node is too similar to node i given its score relative to the base node
                if (neighborSimilarity >= minAcceptedSimilarity)
                {
                    return true;
                }
            }
        }

        return false;
    }
}