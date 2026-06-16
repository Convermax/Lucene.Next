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
internal sealed class DisiPriorityQueueN : DisiPriorityQueue
{
    internal static int LeftNode(int node)
    {
        return ((node + 1) << 1) - 1;
    }

    internal static int RightNode(int leftNode)
    {
        return leftNode + 1;
    }

    internal static int ParentNode(int node)
    {
        return ((node + 1) >>> 1) - 1;
    }

    private readonly DisiWrapper[] heap;
    private int size;
    internal DisiPriorityQueueN(int maxSize)
    {
        heap = new DisiWrapper[maxSize];
        size = 0;
    }

    public override int Size()
    {
        return size;
    }

    public override DisiWrapper Top()
    {
        return heap[0];
    }

    public override DisiWrapper Top2()
    {
        switch (Size())
        {
            case 0:
            case 1:
                return null;
            case 2:
                return heap[1];
            default:
                if (heap[1].doc <= heap[2].doc)
                {
                    return heap[1];
                }
                else
                {
                    return heap[2];
                }

                break;
        }
    }

    public override DisiWrapper TopList()
    {
        DisiWrapper[] heap = this.heap;
        int size = this.size;
        DisiWrapper list = heap[0];
        list.next = null;
        if (size >= 3)
        {
            list = TopList(list, heap, size, 1);
            list = TopList(list, heap, size, 2);
        }
        else if (size == 2 && heap[1].doc == list.doc)
        {
            list = Prepend(heap[1], list);
        }

        return list;
    }

    // prepend w1 (iterator) to w2 (list)
    private DisiWrapper Prepend(DisiWrapper w1, DisiWrapper w2)
    {
        w1.next = w2;
        return w1;
    }

    private DisiWrapper TopList(DisiWrapper list, DisiWrapper[] heap, int size, int i)
    {
        DisiWrapper w = heap[i];
        if (w.doc == list.doc)
        {
            list = Prepend(w, list);
            int left = LeftNode(i);
            int right = RightNode(left);
            if (right < size)
            {
                list = TopList(list, heap, size, left);
                list = TopList(list, heap, size, right);
            }
            else if (left < size && heap[left].doc == list.doc)
            {
                list = Prepend(heap[left], list);
            }
        }

        return list;
    }

    public override DisiWrapper Add(DisiWrapper entry)
    {
        DisiWrapper[] heap = this.heap;
        int size = this.size;
        heap[size] = entry;
        UpHeap(size);
        this.size = size + 1;
        return heap[0];
    }

    public override void AddAll(DisiWrapper[] entries, int offset, int len)
    {
        // Nothing to do if empty:
        if (len == 0)
        {
            return;
        }

        // Fail early if we're going to over-fill:
        if (size + len > heap.Length)
        {
            throw new IndexOutOfBoundsException("Cannot add " + len + " elements to a queue with remaining capacity " + (heap.Length - size));
        }

        // Copy the entries over to our heap array:
        Array.Copy(entries, offset, heap, size, len);
        size += len;
        // Heapify in bulk:
        int firstLeafIndex = size >>> 1;
        for (int rootIndex = firstLeafIndex - 1; rootIndex >= 0; rootIndex--)
        {
            int parentIndex = rootIndex;
            DisiWrapper parent = heap[parentIndex];
            while (parentIndex < firstLeafIndex)
            {
                int childIndex = LeftNode(parentIndex);
                int rightChildIndex = RightNode(childIndex);
                DisiWrapper child = heap[childIndex];
                if (rightChildIndex < size && heap[rightChildIndex].doc < child.doc)
                {
                    child = heap[rightChildIndex];
                    childIndex = rightChildIndex;
                }

                if (child.doc >= parent.doc)
                {
                    break;
                }

                heap[parentIndex] = child;
                parentIndex = childIndex;
            }

            heap[parentIndex] = parent;
        }
    }

    public override DisiWrapper Pop()
    {
        DisiWrapper[] heap = this.heap;
        DisiWrapper result = heap[0];
        int i = --size;
        heap[0] = heap[i];
        heap[i] = null;
        DownHeap(i);
        return result;
    }

    public override DisiWrapper UpdateTop()
    {
        DownHeap(size);
        return heap[0];
    }

    internal override DisiWrapper UpdateTop(DisiWrapper topReplacement)
    {
        heap[0] = topReplacement;
        return UpdateTop();
    }

    public override void Clear()
    {
        DummyArrays.Fill(heap, null);
        size = 0;
    }

    internal void UpHeap(int i)
    {
        DisiWrapper node = heap[i];
        int nodeDoc = node.doc;
        int j = ParentNode(i);
        while (j >= 0 && nodeDoc < heap[j].doc)
        {
            heap[i] = heap[j];
            i = j;
            j = ParentNode(j);
        }

        heap[i] = node;
    }

    internal void DownHeap(int size)
    {
        int i = 0;
        DisiWrapper node = heap[0];
        int j = LeftNode(i);
        if (j < size)
        {
            int k = RightNode(j);
            if (k < size && heap[k].doc < heap[j].doc)
            {
                j = k;
            }

            if (heap[j].doc < node.doc)
            {
                do
                {
                    heap[i] = heap[j];
                    i = j;
                    j = LeftNode(i);
                    k = RightNode(j);
                    if (k < size && heap[k].doc < heap[j].doc)
                    {
                        j = k;
                    }
                }
                while (j < size && heap[j].doc < node.doc);
                heap[i] = node;
            }
        }
    }

    public override override IEnumerator<DisiWrapper> GetEnumerator()
    {
        return DummyArrays.AsList(heap).SubList(0, size).GetEnumerator();
    }
}