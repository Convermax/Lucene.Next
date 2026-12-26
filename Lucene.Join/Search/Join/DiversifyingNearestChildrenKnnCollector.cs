using Lucene.Internal.Hppc;
using Lucene.Search.Knn;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// This collects the nearest children vectors. Diversifying the results over the provided parent
/// filter. This means the nearest children vectors are returned, but only one per parent
/// </summary>
internal class DiversifyingNearestChildrenKnnCollector : AbstractKnnCollector
{
    private readonly BitSet parentBitSet;
    private readonly NodeIdCachingHeap heap;

    /// <summary>
    /// Create a new object for joining nearest child kNN documents with a parent bitset
    /// </summary>
    /// <param name="k">The number of joined parent documents to collect</param>
    /// <param name="visitLimit">how many child vectors can be visited</param>
    /// <param name="parentBitSet">The leaf parent bitset</param>
    public DiversifyingNearestChildrenKnnCollector(int k, int visitLimit, BitSet parentBitSet) : this(k, visitLimit, null, parentBitSet)
    {
    }

    /// <summary>
    /// Create a new object for joining nearest child kNN documents with a parent bitset
    /// </summary>
    /// <param name="k">The number of joined parent documents to collect</param>
    /// <param name="visitLimit">how many child vectors can be visited</param>
    /// <param name="searchStrategy">The search strategy to use</param>
    /// <param name="parentBitSet">The leaf parent bitset</param>
    public DiversifyingNearestChildrenKnnCollector(int k, int visitLimit, KnnSearchStrategy searchStrategy, BitSet parentBitSet) : base(k, visitLimit, searchStrategy)
    {
        this.parentBitSet = parentBitSet;
        this.heap = new NodeIdCachingHeap(k);
    }

    /// <summary>
    /// <para>
    /// If the heap is not full (size is less than the initialSize provided to the constructor), adds a
    /// new node-and-score element. If the heap is full, compares the score against the current top
    /// score, and replaces the top element if newScore is better than (greater than unless the heap is
    /// reversed), the current top score.
    /// </para>
    /// <para>
    /// If docId's parent node has previously been collected and the provided nodeScore is less than
    /// the stored score it will not be collected.
    /// </para>
    /// </summary>
    /// <param name="docId">the neighbor docId</param>
    /// <param name="nodeScore">the score of the neighbor, relative to some other node</param>
    public override bool Collect(int docId, float nodeScore)
    {
        if (Asserts.Enabled && !(!parentBitSet.Get(docId)))
            throw new InvalidOperationException("!parentBitSet.Get(docId)");
        int parentNode = parentBitSet.NextSetBit(docId);
        return heap.InsertWithOverflow(docId, parentNode, nodeScore);
    }

    public override float MinCompetitiveSimilarity => heap.size >= K ? heap.TopScore() : float.NegativeInfinity;

    public override string ToString()
    {
        return "ToParentJoinKnnCollector[k=" + K + ", size=" + heap.size + "]";
    }

    public override TopDocs GetTopDocs()
    {
        if (Asserts.Enabled && !(heap.size <= K))
            throw new InvalidOperationException("Tried to collect more results than the maximum number allowed");
        while (heap.size > K)
        {
            heap.PopToDrain();
        }

        ScoreDoc[] scoreDocs = new ScoreDoc[heap.size];
        for (int i = 1; i <= scoreDocs.Length; i++)
        {
            scoreDocs[scoreDocs.Length - i] = new ScoreDoc(heap.TopNode(), heap.TopScore());
            heap.PopToDrain();
        }

        TotalHitsRelation relation = EarlyTerminated ? TotalHitsRelation.GreaterThanOrEqualTo : TotalHitsRelation.EqualTo;
        return new TopDocs(new TotalHits(VisitedCount, relation), scoreDocs);
    }

    public override int NumCollected => heap.size;

    /// <summary>
    /// <para>
    /// This is a minimum binary heap, inspired by <see cref="Lucene.Util.LongHeap"/>. But instead
    /// of encoding and using `long` values. Node ids and scores are kept separate. Additionally, this
    /// prevents duplicate nodes from being added.
    /// </para>
    /// <para>
    /// So, for every node added, we will update its score if the newly provided score is better.
    /// Every time we update a node's stored score, we ensure the heap's order.
    /// </para>
    /// </summary>
    private class NodeIdCachingHeap
    {
        private readonly int maxSize;

        // Parallel primitive arrays; index 0 is unused (heap is 1-based).
        private int[] childNodes;
        private int[] parentNodes;
        private float[] scores;
        internal int size = 0;

        // Used to keep track of nodeId -> positionInHeap. This way when new scores are added for a
        // node, the heap can be
        // updated efficiently.
        private readonly IntIntHashMap nodeIdHeapIndex;
        private bool closed = false;

        public NodeIdCachingHeap(int maxSize)
        {
            int heapSize;
            if (maxSize < 1 || maxSize >= ArrayUtil.MaxArrayLength)
            {
                // Throw exception to prevent confusing OOME:
                throw new ArgumentException("maxSize must be > 0 and < " + (ArrayUtil.MaxArrayLength - 1) + "; got: " + maxSize);
            }
            // NOTE: we add +1 because all access to heap is 1-based not 0-based.  heap[0] is unused.
            heapSize = maxSize + 1;
            this.maxSize = maxSize;
            this.childNodes = new int[heapSize];
            this.parentNodes = new int[heapSize];
            this.scores = new float[heapSize];
            this.nodeIdHeapIndex = new IntIntHashMap(maxSize);
        }

        public int TopNode()
        {
            return childNodes[1];
        }

        public float TopScore()
        {
            return scores[1];
        }

        private void GrowArrays()
        {
            childNodes = ArrayUtil.Grow(childNodes);
            parentNodes = ArrayUtil.Grow(parentNodes);
            scores = ArrayUtil.Grow(scores);
        }

        private void PushIn(int nodeId, int parentId, float score)
        {
            size++;
            if (size == childNodes.Length)
            {
                GrowArrays();
            }

            childNodes[size] = nodeId;
            parentNodes[size] = parentId;
            scores[size] = score;
            UpHeap(size);
        }

        private void UpdateElement(int heapIndex, int nodeId, int parentId, float score)
        {
            if (Asserts.Enabled && !(parentNodes[heapIndex] == parentId))
                throw new InvalidOperationException("attempted to update heap element value but with a different parent id");
            float oldScore = scores[heapIndex];
            childNodes[heapIndex] = nodeId;
            scores[heapIndex] = score;
            // Since we are a min heap, if the new value is less, we need to make sure to bubble it up
            if (score < oldScore)
            {
                UpHeap(heapIndex);
            }
            else
            {
                DownHeap(heapIndex);
            }
        }

        /// <summary>
        /// <para>
        /// Adds a value to an heap in log(size) time. If the number of values would exceed the heap's
        /// maxSize, the least value is discarded.
        /// </para>
        /// <para>
        /// If `node` already exists in the heap, this will return true if the stored score is updated
        /// OR the heap is not currently at the maxSize.
        /// </para>
        /// </summary>
        /// <returns>whether the value was added or updated</returns>
        public virtual bool InsertWithOverflow(int node, int parentNode, float score)
        {
            if (closed)
            {
                throw new InvalidOperationException();
            }
            // Fast reject: heap is full and the new score cannot beat the current minimum.
            // All stored scores are >= scores[1] (min-heap property), so no existing-parent
            // update is possible either. Skip the hash map lookup entirely.
            if (size >= maxSize && (score < scores[1] || (score == scores[1] && node > childNodes[1])))
            {
                return false;
            }

            int cursor = nodeIdHeapIndex.IndexOf(parentNode);
            if (cursor >= 0)
            {
                int existingIndex = nodeIdHeapIndex.IndexGet(cursor);
                if (scores[existingIndex] < score)
                {
                    UpdateElement(existingIndex, node, parentNode, score);
                    return true;
                }

                return false;
            }

            if (size >= maxSize)
            {
                UpdateTop(node, parentNode, score);
                return true;
            }

            PushIn(node, parentNode, score);
            return true;
        }

        internal void PopToDrain()
        {
            closed = true;
            if (size > 0)
            {
                childNodes[1] = childNodes[size]; // move last to first
                parentNodes[1] = parentNodes[size];
                scores[1] = scores[size];
                size--;
                DownHeapWithoutIndexUpdate(1); // adjust heap
            }
            else
            {
                throw new InvalidOperationException("The heap is empty");
            }
        }

        private void UpdateTop(int nodeId, int parentId, float score)
        {
            nodeIdHeapIndex.Remove(parentNodes[1]);
            childNodes[1] = nodeId;
            parentNodes[1] = parentId;
            scores[1] = score;
            DownHeap(1);
        }

        /// <summary>
        /// Returns the number of elements currently stored in the PriorityQueue.
        /// </summary>
        public int Count => size;

        /// <summary>
        /// Returns true if the element at heap position <c>k</c> should be evicted before the element
        /// at position <c>j</c> (i.e. a is "less than" b in the min-heap ordering). Lower score loses
        /// first; ties are broken by higher child id losing first.
        /// </summary>
        private bool IsLessThan(float scoreK, int childIdK, float scoreJ, int childIdJ)
        {
            if (scoreK != scoreJ)
                return scoreK < scoreJ;
            return childIdK > childIdJ;
        }

        private void UpHeap(int origPos)
        {
            int i = origPos;
            int savedChild = childNodes[i];
            int savedParent = parentNodes[i];
            float savedScore = scores[i];
            int j = i >>> 1;
            while (j > 0 && IsLessThan(savedScore, savedChild, scores[j], childNodes[j]))
            {
                childNodes[i] = childNodes[j];
                parentNodes[i] = parentNodes[j];
                scores[i] = scores[j];
                nodeIdHeapIndex.Put(parentNodes[i], i);
                i = j;
                j = j >>> 1;
            }

            nodeIdHeapIndex.Put(savedParent, i);
            childNodes[i] = savedChild;
            parentNodes[i] = savedParent;
            scores[i] = savedScore;
        }

        private int DownHeap(int i)
        {
            int savedChild = childNodes[i];
            int savedParent = parentNodes[i];
            float savedScore = scores[i];
            int j = i << 1; // left child
            int k = j + 1;
            if (k <= size && IsLessThan(scores[k], childNodes[k], scores[j], childNodes[j]))
            {
                j = k;
            }
            while (j <= size && IsLessThan(scores[j], childNodes[j], savedScore, savedChild))
            {
                childNodes[i] = childNodes[j];
                parentNodes[i] = parentNodes[j];
                scores[i] = scores[j];
                nodeIdHeapIndex.Put(parentNodes[i], i);
                i = j;
                j = i << 1;
                k = j + 1;
                if (k <= size && IsLessThan(scores[k], childNodes[k], scores[j], childNodes[j]))
                {
                    j = k;
                }
            }

            nodeIdHeapIndex.Put(savedParent, i);
            childNodes[i] = savedChild;
            parentNodes[i] = savedParent;
            scores[i] = savedScore;
            return i;
        }

        // Used only during popToDrain: the index map is never read again after closed=true,
        // so we skip the map updates for speed.
        private void DownHeapWithoutIndexUpdate(int i)
        {
            int savedChild = childNodes[i];
            int savedParent = parentNodes[i];
            float savedScore = scores[i];
            int j = i << 1; // left child
            int k = j + 1;
            if (k <= size && IsLessThan(scores[k], childNodes[k], scores[j], childNodes[j]))
            {
                j = k;
            }
            while (j <= size && IsLessThan(scores[j], childNodes[j], savedScore, savedChild))
            {
                childNodes[i] = childNodes[j];
                parentNodes[i] = parentNodes[j];
                scores[i] = scores[j];
                i = j;
                j = i << 1;
                k = j + 1;
                if (k <= size && IsLessThan(scores[k], childNodes[k], scores[j], childNodes[j]))
                {
                    j = k;
                }
            }

            childNodes[i] = savedChild;
            parentNodes[i] = savedParent;
            scores[i] = savedScore;
        }
    }
}
