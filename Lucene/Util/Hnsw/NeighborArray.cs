namespace Lucene.Util.Hnsw;

/// <summary>
/// NeighborArray encodes the neighbors of a node and their mutual scores in the HNSW graph as a pair
/// of growable arrays. Nodes are arranged in the sorted order of their scores in descending order
/// (if scoresDescOrder is true), or in the ascending order of their scores (if scoresDescOrder is
/// false)
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class NeighborArray
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(NeighborArray));
    private readonly bool scoresDescOrder;
    private int size;
    private readonly int maxSize;
    private float[] scores;
    private int[] nodes;
    private int sortedNodeSize;
    private readonly LongConsumer onHeapMemoryUsageListener;
    public NeighborArray(int maxSize, bool descOrder) : this(maxSize, descOrder, null)
    {
    }

    public NeighborArray(int maxSize, bool descOrder, LongConsumer onHeapMemoryUsageListener)
    {
        this.maxSize = maxSize;
        nodes = new int[maxSize / 8];
        scores = new float[maxSize / 8];
        this.scoresDescOrder = descOrder;
        this.onHeapMemoryUsageListener = onHeapMemoryUsageListener;
        if (onHeapMemoryUsageListener != null)
        {
            onHeapMemoryUsageListener(BASE_RAM_BYTES_USED + RamUsageEstimator.SizeOf(nodes) + RamUsageEstimator.SizeOf(scores));
        }
    }

    /// <summary>
    /// Add a new node to the NeighborArray. The new node must be worse than all previously stored
    /// nodes. This cannot be called after <see cref="AddOutOfOrder(int, float)"/>
    /// </summary>
    public virtual void AddInOrder(int newNode, float newScore)
    {
        if (Asserts.Enabled && !(size == sortedNodeSize))
            throw new InvalidOperationException("cannot call addInOrder after addOutOfOrder");
        if (size == maxSize)
        {
            throw new InvalidOperationException("No growth is allowed");
        }

        if (size > 0)
        {
            float previousScore = scores[size - 1];
            if (Asserts.Enabled && !((scoresDescOrder && (previousScore >= newScore)) || (scoresDescOrder == false && (previousScore <= newScore))))
                throw new InvalidOperationException("Nodes are added in an incorrect order! Comparing " + newScore + " to " + IntStream.Range(0, size).MapToObj((i) => "" + scores[i]).Collect(Collectors.Joining(", ", "[", "]")));
        }

        GrowArrays();
        nodes[size] = newNode;
        scores[size] = newScore;
        ++size;
        ++sortedNodeSize;
    }

    /// <summary>
    /// Grow the [#scores] and [#nodes] fields if they are full, up to [#maxSize]. Grow in larger steps.
    /// </summary>
    private void GrowArrays()
    {
        if (size == maxSize)
        {
            throw new InvalidOperationException("Cannot grow beyond maxSize: " + maxSize);
        }

        if (size == nodes.Length)
        {
            int oldLength = nodes.Length;
            nodes = ArrayUtil.GrowInRange(nodes, size + 1, maxSize);
            scores = ArrayUtil.GrowInRange(scores, size + 1, maxSize);
            AlertOnHeapMemoryUsageChange(nodes.Length, oldLength);
        }
    }

    /// <summary>
    /// Add node and newScore but do not insert as sorted
    /// </summary>
    public virtual void AddOutOfOrder(int newNode, float newScore)
    {
        if (size == maxSize)
        {
            throw new InvalidOperationException("No growth is allowed");
        }

        GrowArrays();
        nodes[size] = newNode;
        scores[size] = newScore;
        size++;
    }

    private void AlertOnHeapMemoryUsageChange(int newLength, int previousLength)
    {
        if (onHeapMemoryUsageListener != null)
        {
            int lengthDelta = newLength - previousLength;
            onHeapMemoryUsageListener((long)lengthDelta * sizeof(int) + (long)lengthDelta * sizeof(float));
        }
    }

    /// <summary>
    /// <para>
    /// In addition to <see cref="AddOutOfOrder(int, float)"/>, this function will also remove the
    /// least-diverse node if the node array is full after insertion
    /// </para>
    /// <para>
    /// In multi-threading environment, this method need to be locked as it will be called by
    /// multiple threads while other add method is only supposed to be called by one thread.
    /// </para>
    /// </summary>
    /// <param name="nodeId">node Id of the owner of this NeighbourArray</param>
    public virtual void AddAndEnsureDiversity(int newNode, float newScore, int nodeId, IUpdateableRandomVectorScorer scorer)
    {
        AddOutOfOrder(newNode, newScore);
        if (size < maxSize)
        {
            return;
        }

        // we're oversize, need to do diversity check and pop out the least diverse neighbour
        scorer.SetScoringOrdinal(nodeId);
        RemoveIndex(FindWorstNonDiverse(scorer));
        if (Asserts.Enabled && !(size == maxSize - 1))
            throw new InvalidOperationException("size==maxSize-1");
    }

    /// <summary>
    /// Sort the array according to scores, and return the sorted indexes of previous unsorted nodes
    /// (unchecked nodes)
    /// </summary>
    /// <returns>indexes of newly sorted (unchecked) nodes, in ascending order, or null if the array is
    ///     already fully sorted</returns>
    internal virtual int[] Sort(IRandomVectorScorer scorer)
    {
        if (size == sortedNodeSize)
        {
            // all nodes checked and sorted
            return null;
        }

        if (Asserts.Enabled && !(sortedNodeSize < size))
            throw new InvalidOperationException("sortedNodeSize<size");
        int[] uncheckedIndexes = new int[size - sortedNodeSize];
        int count = 0;
        while (sortedNodeSize != size)
        {
            // TODO: Instead of doing an array copy on every insertion, I think we can do better here:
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

        Arrays.Sort(uncheckedIndexes);
        return uncheckedIndexes;
    }

    /// <summary>
    /// insert the first unsorted node into its sorted position
    /// </summary>
    private int InsertSortedInternal(IRandomVectorScorer scorer)
    {
        if (Asserts.Enabled && !(sortedNodeSize < size))
            throw new InvalidOperationException("Call this method only when there's unsorted node");
        int tmpNode = nodes[sortedNodeSize];
        float tmpScore = scores[sortedNodeSize];
        if (float.IsNaN(tmpScore))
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
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual int[] Nodes()
    {
        return nodes;
    }

    /// <summary>
    /// Get the score at the given index
    /// </summary>
    /// <param name = "i">index of the score to get</param>
    /// <returns>the score at the given index</returns>
    public virtual float GetScores(int i)
    {
        return scores[i];
    }

    public virtual void Clear()
    {
        size = 0;
        sortedNodeSize = 0;
        Arrays.Fill(nodes, 0, size, 0);
        Arrays.Fill(scores, 0, size, 0F);
    }

    internal virtual void RemoveLast()
    {
        if (Asserts.Enabled && !(size > 0))
            throw new InvalidOperationException("size>0");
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
        int insertionPoint = Arrays.BinarySearch(scores, 0, bound, newScore);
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
    private int FindWorstNonDiverse(IUpdateableRandomVectorScorer scorer)
    {
        int[] uncheckedIndexes = Sort(scorer);
        if (Asserts.Enabled && !(uncheckedIndexes != null))
            throw new InvalidOperationException("We will always have something unchecked");
        int uncheckedCursor = uncheckedIndexes.Length - 1;
        for (int i = size - 1; i > 0; i--)
        {
            if (uncheckedCursor < 0)
            {
                // no unchecked node left
                break;
            }

            scorer.SetScoringOrdinal(nodes[i]);
            if (IsWorstNonDiverse(i, uncheckedIndexes, uncheckedCursor, scorer))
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

    private bool IsWorstNonDiverse(int candidateIndex, int[] uncheckedIndexes, int uncheckedCursor, IRandomVectorScorer scorer)
    {
        float minAcceptedSimilarity = scores[candidateIndex];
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
            if (Asserts.Enabled && !(candidateIndex > uncheckedIndexes[uncheckedCursor]))
                throw new InvalidOperationException("candidateIndex>uncheckedIndexes[uncheckedCursor]");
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

    public virtual int MaxSize()
    {
        return maxSize;
    }
}
