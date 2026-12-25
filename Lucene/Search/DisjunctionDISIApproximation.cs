using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// A <see cref="DocIdSetIterator"/> which is a disjunction of the approximations of the provided
/// iterators.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class DisjunctionDISIApproximation : AbstractDocIdSetIterator
{
    // Doc ID window that a single #intoArray call loads at a time. It matches
    // MaxScoreBulkScorer#InnerWindowSize and DenseConjunctionBulkScorer#WindowSize so that a
    // single window covers a full scoring window, with a bit set that stays cache-resident.
    private static readonly int WindowSize = 4096;

    public static DisjunctionDISIApproximation Of(ICollection<DisiWrapper> subIterators, long leadCost)
    {
        return new DisjunctionDISIApproximation(subIterators, leadCost);
    }

    // Heap of iterators that lead iteration.
    private readonly DisiPriorityQueue leadIterators;
    // List of iterators that will likely advance on every call to nextDoc() / advance()
    private readonly DisiWrapper[] otherIterators;
    private readonly long cost;
    private DisiWrapper leadTop;
    // The document of the second in the heap, or -1 if it is not known. As long as leadTop is not behind it, the heap would stay as it is. Java looks
    // at the heap for every document.
    private int secondDoc = -1;
    private int minOtherDoc;
    private FixedBitSet window; // lazily allocated by #intoArray

    public DisjunctionDISIApproximation(ICollection<DisiWrapper> subIterators, long leadCost)
    {
        DisiWrapper[] wrappers = subIterators.ToArray();
        // Sort by descending cost.
        Arrays.Sort(wrappers, Comparator.ComparingLong<DisiWrapper>((w) => w.Cost).Reversed());
        long reorderThreshold = leadCost + (leadCost >> 1);
        if (reorderThreshold < 0)
        {
            // overflow
            reorderThreshold = long.MaxValue;
        }

        // track total cost
        long cost = 0;
        // Split `wrappers` into those that will remain out of the PQ, and those that will go in
        // (PQ entries at the end). `lastIdx` is the last index of the wrappers that will remain out.
        long reorderCost = 0;
        int lastIdx = wrappers.Length - 1;
        for (; lastIdx >= 0; lastIdx--)
        {
            long lastCost = wrappers[lastIdx].Cost;
            long inc = Math.Min(lastCost, leadCost);
            if (reorderCost + inc < 0 || reorderCost + inc > reorderThreshold)
            {
                break;
            }

            reorderCost += inc;
            cost += lastCost;
        }

        // Make leadIterators not empty. This helps save conditionals in the implementation which are
        // rarely tested.
        if (lastIdx == wrappers.Length - 1)
        {
            cost += wrappers[lastIdx].Cost;
            lastIdx--;
        }

        // Build the PQ:
        if (Asserts.Enabled && !(lastIdx >= -1 && lastIdx < wrappers.Length - 1))
            throw new InvalidOperationException("lastIdx>=-1&&lastIdx<wrappers.length-1");
        int pqLen = wrappers.Length - lastIdx - 1;
        leadIterators = DisiPriorityQueue.OfMaxSize(pqLen);
        leadIterators.AddAll(wrappers, lastIdx + 1, pqLen);
        // Build the non-PQ list:
        otherIterators = ArrayUtil.CopyOfSubArray(wrappers, 0, lastIdx + 1);
        minOtherDoc = int.MaxValue;
        foreach (DisiWrapper w in otherIterators)
        {
            cost += w.Cost;
            minOtherDoc = Math.Min(minOtherDoc, w.Doc);
        }

        this.cost = cost;
        leadTop = leadIterators.Top;
    }

    public override long Cost => cost;

    public override int NextDoc()
    {
        if (leadTop.Doc < minOtherDoc)
        {
            DisiWrapper leadTop = this.leadTop;
            int curDoc = leadTop.Doc;
            do
            {
                leadTop.Doc = leadTop.Approximation.NextDoc();
                if (leadTop.Doc > secondDoc)
                {
                    this.leadTop = leadTop = leadIterators.UpdateTop();
                    secondDoc = leadIterators.Top2Doc;
                }
            }
            while (leadTop.Doc == curDoc);
            return doc = Math.Min(leadTop.Doc, minOtherDoc);
        }
        else
        {
            return Advance(minOtherDoc + 1);
        }
    }

    public override int Advance(int target)
    {
        while (leadTop.Doc < target)
        {
            leadTop.Doc = leadTop.Approximation.Advance(target);
            leadTop = leadIterators.UpdateTop();
            secondDoc = -1;
        }

        minOtherDoc = int.MaxValue;
        foreach (DisiWrapper w in otherIterators)
        {
            if (w.Doc < target)
            {
                w.Doc = w.Approximation.Advance(target);
            }

            minOtherDoc = Math.Min(minOtherDoc, w.Doc);
        }

        return doc = Math.Min(leadTop.Doc, minOtherDoc);
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        while (leadTop.Doc < upTo)
        {
            leadTop.Approximation.IntoBitSet(upTo, bitSet, offset);
            leadTop.Doc = leadTop.Approximation.DocID;
            leadTop = leadIterators.UpdateTop();
            secondDoc = -1;
        }

        minOtherDoc = int.MaxValue;
        foreach (DisiWrapper w in otherIterators)
        {
            w.Approximation.IntoBitSet(upTo, bitSet, offset);
            w.Doc = w.Approximation.DocID;
            minOtherDoc = Math.Min(minOtherDoc, w.Doc);
        }

        doc = Math.Min(leadTop.Doc, minOtherDoc);
    }

    public override int IntoArray(int upTo, int[] docs)
    {
        if (Asserts.Enabled && !(docs.Length > 0))
            throw new InvalidOperationException("docs.Length>0");
        // Loading a window of doc IDs through #intoBitSet performs one bulk load and one heap update
        // per sub-iterator, while advancing one doc at a time performs a heap update per matching doc.
        // The current doc always falls into the first window, so the loop below normally runs a single
        // iteration. It only guards against a window that yields no doc, which callers would read as
        // "no doc left below upTo".
        int windowSize = Math.Min(docs.Length, WindowSize);
        while (doc < upTo)
        {
            if (window == null)
            {
                window = new FixedBitSet(WindowSize);
            }
            else
            {
                window.Clear();
            }

            int windowMin = doc;
            int windowMax = (int)Math.Min(upTo, (long)windowMin + windowSize);
            IntoBitSet(windowMax, window, windowMin);
            int size = window.IntoArray(0, windowMax - windowMin, windowMin, docs);
            if (size != 0)
            {
                return size;
            }
        }

        return 0;
    }

    /// <summary>
    /// Return the linked list of iterators positioned on the current doc.
    /// </summary>
    public DisiWrapper GetTopList()
    {
        if (leadTop.Doc < minOtherDoc)
        {
            if (leadTop.Doc < secondDoc)
            {
                leadTop.Next = null;
                return leadTop;
            }

            return leadIterators.GetTopList();
        }
        else
        {
            return ComputeTopList();
        }
    }

    private DisiWrapper ComputeTopList()
    {
        if (Asserts.Enabled && !(leadTop.Doc >= minOtherDoc))
            throw new InvalidOperationException("leadTop.doc>=minOtherDoc");
        DisiWrapper topList = null;
        if (leadTop.Doc == minOtherDoc)
        {
            topList = leadIterators.GetTopList();
        }

        foreach (DisiWrapper w in otherIterators)
        {
            if (w.Doc == minOtherDoc)
            {
                w.Next = topList;
                topList = w;
            }
        }

        return topList;
    }

    public override int DocIDRunEnd
    {
        get
        {
            // Trade off longer run detection for a cheaper per-doc call: only inspect heap-led clauses
            // that are already positioned on the current doc. Other iterators may be coincident with the
            // current doc and have longer runs, or be the only clauses on the current doc, but scanning
            // them here would cost O(N) on every call.
            int maxDocIDRunEnd = base.DocIDRunEnd;
            if (leadTop.Doc == doc)
            {
                for (DisiWrapper w = leadIterators.GetTopList(); w != null; w = w.Next)
                {
                    maxDocIDRunEnd = Math.Max(maxDocIDRunEnd, w.Approximation.DocIDRunEnd);
                }
            }

            return maxDocIDRunEnd;
        }
    }
}
