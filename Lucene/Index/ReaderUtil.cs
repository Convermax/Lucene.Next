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
public sealed class ReaderUtil
{
    private static readonly int[] EMPTY_INT_ARRAY = new int[0];
    // no instance
    private ReaderUtil()
    {
    }

    /// <summary>
    /// Walks up the reader tree and return the given context's top level reader context, or in other
    /// words the reader tree's root context.
    /// </summary>
    public static IndexReaderContext GetTopLevelContext(IndexReaderContext context)
    {
        while (context.parent != null)
        {
            context = context.parent;
        }

        return context;
    }

    /// <summary>
    /// Returns index of the searcher/reader for document <code>n</code> in the array used to construct
    /// this searcher/reader.
    /// </summary>
    public static int SubIndex(int n, int[] docStarts)
    {
        // find searcher/reader for doc n:
        int size = docStarts.Length;
        // search starts array
        int lo = 0;
        // for first element less than n, return its index
        int hi = size - 1;
        while (hi >= lo)
        {
            int mid = (lo + hi) >>> 1;
            int midValue = docStarts[mid];
            if (n < midValue)
            {
                hi = mid - 1;
            }
            else if (n > midValue)
            {
                lo = mid + 1;
            }
            else
            {
                // found a match
                while (mid + 1 < size && docStarts[mid + 1] == midValue)
                {
                    // scan to last match
                    mid++;
                }

                return mid;
            }
        }

        return hi;
    }

    /// <summary>
    /// Returns index of the searcher/reader for document <code>n</code> in the array used to construct
    /// this searcher/reader.
    /// </summary>
    public static int SubIndex(int n, IList<LeafReaderContext> leaves)
    {
        // find searcher/reader for doc n:
        int size = leaves.Count;
        // search starts array
        int lo = 0;
        // for first element less than n, return its index
        int hi = size - 1;
        while (hi >= lo)
        {
            int mid = (lo + hi) >>> 1;
            int midValue = leaves[mid].docBase;
            if (n < midValue)
            {
                hi = mid - 1;
            }
            else if (n > midValue)
            {
                lo = mid + 1;
            }
            else
            {
                // found a match
                while (mid + 1 < size && leaves[mid + 1].docBase == midValue)
                {
                    // scan to last match
                    mid++;
                }

                return mid;
            }
        }

        return hi;
    }

    /// <summary>
    /// Partitions global doc IDs from ScoreDoc array by leaf. Extracts doc IDs, sorts them, and
    /// partitions across leaves.
    /// </summary>
    /// <param name = "hits">the ScoreDoc array (typically from TopDocs.scoreDocs)</param>
    /// <param name = "leaves">the index reader's leaves</param>
    /// <returns>array indexed by leaf ord, containing global doc IDs for that leaf (empty if no hits)</returns>
    public static int[][] PartitionByLeaf(ScoreDoc[] hits, IList<LeafReaderContext> leaves)
    {
        int numLeaves = leaves.Count;
        int[][] result = new int[numLeaves][];
        if (hits.Length == 0)
        {
            DummyArrays.Fill(result, EMPTY_INT_ARRAY);
            return result;
        }

        int[] sortedDocIds = new int[hits.Length];
        for (int i = 0; i < hits.Length; i++)
        {
            sortedDocIds[i] = hits[i].doc;
        }

        DummyArrays.Sort(sortedDocIds);
        int from = 0;
        int leafIdx = 0;
        for (; leafIdx < numLeaves && from < sortedDocIds.Length; leafIdx++)
        {
            LeafReaderContext leaf = leaves[leafIdx];
            int leafEnd = leaf.docBase + leaf.Reader().MaxDoc();
            if (sortedDocIds[from] >= leafEnd)
            {
                result[leafIdx] = EMPTY_INT_ARRAY;
                continue;
            }

            int to = DummyArrays.BinarySearch(sortedDocIds, from, sortedDocIds.Length, leafEnd);
            if (to < 0)
            {
                to = -to - 1;
            }

            int count = to - from;
            if (!(count > 0))
                throw new InvalidOperationException("count>0");
            result[leafIdx] = new int[count];
            Array.Copy(sortedDocIds, from, result[leafIdx], 0, count);
            from = to;
        }

        DummyArrays.Fill(result, leafIdx, numLeaves, EMPTY_INT_ARRAY);
        return result;
    }
}