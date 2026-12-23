using Lucene.Search;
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

namespace Lucene.Index;
/// <summary>
/// Merges the doc iterators of several doc-values layers (ordered newest first) into the union of
/// their docs and tracks which layer supplies the current value: the newest layer positioned on the
/// current doc. Backed by a binary min-heap keyed by (docID, layer index), so advancing only
/// re-positions the layers sitting on the current doc (the rest keep their place) instead of
/// scanning every layer per doc. Shared by {@link OverlayNumericDocValues}, {@link
/// OverlayBinaryDocValues} and {@link OverlaySortedNumericDocValues}; layers are advanced with
/// {@code advance} only (never {@code advanceExact}) so iteration and random access can be
/// interleaved on the same instance; {@link OverlaySortedNumericDocValues} additionally calls {@code
/// advanceExact} on a layer's current doc, which does not move it.
/// </summary>
internal sealed class DocValuesOverlayMerger
{
    private readonly DocValuesIterator[] layers; // newest first
    private readonly int[] heap; // 1-based; holds layer indices, ordered by (docID, index)
    private readonly int size;
    private int docID = -1;
    private int winner = -1;

    internal DocValuesOverlayMerger(DocValuesIterator[] layers)
    {
        this.layers = layers;
        this.size = layers.Length;
        this.heap = new int[size + 1];
        // all layers start at docID -1, so indices in natural order are already a valid min-heap
        for (int i = 0; i < size; i++)
        {
            heap[i + 1] = i;
        }
    }

    internal int DocID()
    {
        return docID;
    }

    /// <summary>
    /// Index of the layer supplying the current value, or -1 if the current doc has no value.
    /// </summary>
    internal int ValueLayer()
    {
        return winner;
    }

    internal int NextDoc()
    {
        return Advance(docID + 1);
    }

    internal int Advance(int target)
    {
        while (layers[heap[1]].DocID() < target)
        {
            layers[heap[1]].Advance(target);
            SiftDown();
        }

        docID = layers[heap[1]].DocID();
        winner = docID == DocIdSetIterator.NO_MORE_DOCS ? -1 : heap[1];
        return docID;
    }

    internal bool AdvanceExact(int target)
    {
        while (layers[heap[1]].DocID() < target)
        {
            layers[heap[1]].Advance(target);
            SiftDown();
        }

        docID = target;
        winner = layers[heap[1]].DocID() == target ? heap[1] : -1;
        return winner != -1;
    }

    internal long Cost()
    {
        // Over-estimates the union (a doc in several layers counts once per layer); cost() is only an
        // upper-bound hint.
        long cost = 0;
        foreach (DocValuesIterator layer in layers)
        {
            cost += layer.Cost();
        }

        return cost;
    }

    /// <summary>
    /// Restore the heap after the root layer advanced (its docID only ever increases).
    /// </summary>
    private void SiftDown()
    {
        int i = 1;
        int node = heap[1];
        while (true)
        {
            int left = i << 1;
            if (left > size)
            {
                break;
            }

            int right = left + 1;
            int child = right <= size && Less(heap[right], heap[left]) ? right : left;
            if (Less(heap[child], node) == false)
            {
                break;
            }

            heap[i] = heap[child];
            i = child;
        }

        heap[i] = node;
    }

    private bool Less(int a, int b)
    {
        int da = layers[a].DocID();
        int db = layers[b].DocID();
        if (da != db)
        {
            return da < db;
        }

        return a < b; // same doc: the newer layer (smaller index) wins
    }
}
