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

namespace Lucene.Search;
public sealed class DisjunctionDISIApproximation : AbstractDocIdSetIterator
{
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
    private int minOtherDoc;
    public DisjunctionDISIApproximation(ICollection<DisiWrapper> subIterators, long leadCost)
    {
        DisiWrapper[] wrappers = subIterators.ToArray();
        // Sort by descending cost.
        DummyArrays.Sort(wrappers, Comparator.ComparingLong<DisiWrapper>(((w) => w.cost)).Reversed());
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
            long lastCost = wrappers[lastIdx].cost;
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
            cost += wrappers[lastIdx].cost;
            lastIdx--;
        }

        // Build the PQ:
        if (!(lastIdx >= -1 && lastIdx < wrappers.Length - 1))
            throw new InvalidOperationException("lastIdx>=-1&&lastIdx<wrappers.length-1");
        int pqLen = wrappers.Length - lastIdx - 1;
        leadIterators = DisiPriorityQueue.OfMaxSize(pqLen);
        leadIterators.AddAll(wrappers, lastIdx + 1, pqLen);
        // Build the non-PQ list:
        otherIterators = ArrayUtil.CopyOfSubArray(wrappers, 0, lastIdx + 1);
        minOtherDoc = int.MaxValue;
        foreach (DisiWrapper w in otherIterators)
        {
            cost += w.cost;
            minOtherDoc = Math.Min(minOtherDoc, w.doc);
        }

        this.cost = cost;
        leadTop = leadIterators.Top();
    }

    public override long Cost()
    {
        return cost;
    }

    public override int NextDoc()
    {
        if (leadTop.doc < minOtherDoc)
        {
            int curDoc = leadTop.doc;
            do
            {
                leadTop.doc = leadTop.approximation.NextDoc();
                leadTop = leadIterators.UpdateTop();
            }
            while (leadTop.doc == curDoc);
            return doc = Math.Min(leadTop.doc, minOtherDoc);
        }
        else
        {
            return Advance(minOtherDoc + 1);
        }
    }

    public override int Advance(int target)
    {
        while (leadTop.doc < target)
        {
            leadTop.doc = leadTop.approximation.Advance(target);
            leadTop = leadIterators.UpdateTop();
        }

        minOtherDoc = int.MaxValue;
        foreach (DisiWrapper w in otherIterators)
        {
            if (w.doc < target)
            {
                w.doc = w.approximation.Advance(target);
            }

            minOtherDoc = Math.Min(minOtherDoc, w.doc);
        }

        return doc = Math.Min(leadTop.doc, minOtherDoc);
    }

    public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        while (leadTop.doc < upTo)
        {
            leadTop.approximation.IntoBitSet(upTo, bitSet, offset);
            leadTop.doc = leadTop.approximation.DocID();
            leadTop = leadIterators.UpdateTop();
        }

        minOtherDoc = int.MaxValue;
        foreach (DisiWrapper w in otherIterators)
        {
            w.approximation.IntoBitSet(upTo, bitSet, offset);
            w.doc = w.approximation.DocID();
            minOtherDoc = Math.Min(minOtherDoc, w.doc);
        }

        doc = Math.Min(leadTop.doc, minOtherDoc);
    }

    /// <summary>
    /// Return the linked list of iterators positioned on the current doc.
    /// </summary>
    public DisiWrapper TopList()
    {
        if (leadTop.doc < minOtherDoc)
        {
            return leadIterators.TopList();
        }
        else
        {
            return ComputeTopList();
        }
    }

    private DisiWrapper ComputeTopList()
    {
        if (!(leadTop.doc >= minOtherDoc))
            throw new InvalidOperationException("leadTop.doc>=minOtherDoc");
        DisiWrapper topList = null;
        if (leadTop.doc == minOtherDoc)
        {
            topList = leadIterators.TopList();
        }

        foreach (DisiWrapper w in otherIterators)
        {
            if (w.doc == minOtherDoc)
            {
                w.next = topList;
                topList = w;
            }
        }

        return topList;
    }

    public override int DocIDRunEnd()
    {
        // Trade off longer run detection for a cheaper per-doc call: only inspect heap-led clauses
        // that are already positioned on the current doc. Other iterators may be coincident with the
        // current doc and have longer runs, or be the only clauses on the current doc, but scanning
        // them here would cost O(N) on every call.
        int maxDocIDRunEnd = base.DocIDRunEnd();
        if (leadTop.doc == doc)
        {
            for (DisiWrapper w = leadIterators.TopList(); w != null; w = w.next)
            {
                maxDocIDRunEnd = Math.Max(maxDocIDRunEnd, w.approximation.DocIDRunEnd());
            }
        }

        return maxDocIDRunEnd;
    }
}