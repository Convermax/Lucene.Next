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
    /// Result of partitioning doc IDs by leaf, including the original input ordinals for
    /// scatter/gather. {@code docIdsByLeaf[k]} holds the sorted global doc IDs that fall in leaf
    /// {@code k}, and {@code ordinalsByLeaf[k][i]} is the index in the original {@code globalDocIds}
    /// input array of the doc ID at {@code docIdsByLeaf[k][i]}.
    ///
    /// <p>Both arrays have the same shape: {@code ordinalsByLeaf[k].length == docIdsByLeaf[k].length}
    /// for every leaf {@code k}.
    /// </summary>
    /// <param name = "docIdsByLeaf">per-leaf sorted global doc IDs; {@code docIdsByLeaf[k]} holds the doc IDs
    /// that fall in leaf {@code k} (empty if none)</param>
    /// <param name = "ordinalsByLeaf">per-leaf original input positions; {@code ordinalsByLeaf[k][i]} is the
    /// index in the original input array of the doc ID at {@code docIdsByLeaf[k][i]}</param>
    public record PartitionedHits(int[][] docIdsByLeaf, int[][] ordinalsByLeaf)
    {
    }

    /// <summary>
    /// Partitions global doc IDs by leaf, tracking each doc ID's original position in the input array
    /// so callers can reassemble per-leaf results back to input order (scatter/gather).
    ///
    /// <p>Doc IDs may be supplied in any order (e.g., ranking order); within each leaf the returned
    /// doc IDs are sorted in ascending order. For every partitioned doc ID the result also records its
    /// index in the original {@code globalDocIds} array, so callers can map per-leaf results back to
    /// input order. Callers that do not need the ordinals can simply ignore {@link
    /// PartitionedHits#ordinalsByLeaf()} and use {@link PartitionedHits#docIdsByLeaf()}.
    ///
    /// <p>The input array is not mutated.
    /// </summary>
    /// <param name = "globalDocIds">global doc IDs in any order (e.g., ranking order)</param>
    /// <param name = "leaves">the index reader's leaves</param>
    /// <returns>per-leaf sorted doc IDs alongside per-leaf ordinals into the input array</returns>
    public static PartitionedHits PartitionByLeaf(int[] globalDocIds, IList<LeafReaderContext> leaves)
    {
        int numLeaves = leaves.Count;
        if (globalDocIds.Length == 0)
        {
            int[][] docIdsByLeaf1 = new int[numLeaves][];
            int[][] ordinalsByLeaf1 = new int[numLeaves][];
            DummyArrays.Fill(docIdsByLeaf1, EMPTY_INT_ARRAY);
            DummyArrays.Fill(ordinalsByLeaf1, EMPTY_INT_ARRAY);
            return new PartitionedHits(docIdsByLeaf1, ordinalsByLeaf1);
        }

        // Pack each (docId, ordinal) into a long: docId in the high 32 bits, ordinal in the low 32,
        // then sort with the primitive Arrays.sort(long[]). Both values are non-negative, so ascending
        // long order matches ascending docId order and the ordinal rides along.
        long[] packed = new long[globalDocIds.Length];
        for (int i = 0; i < packed.Length; i++)
        {
            packed[i] = ((long)globalDocIds[i] << 32) | (i & 0xFFFFFFFFL);
        }

        DummyArrays.Sort(packed);

        // Partition into per-leaf slices via binary search on each leaf's end boundary
        int[][] docIdsByLeaf = new int[numLeaves][];
        int[][] ordinalsByLeaf = new int[numLeaves][];
        int from = 0;
        int leafIdx = 0;
        for (; leafIdx < numLeaves && from < packed.Length; leafIdx++)
        {
            LeafReaderContext leaf = leaves[leafIdx];
            long leafEndPacked = ((long)(leaf.docBase + leaf.Reader().MaxDoc())) << 32;
            if (packed[from] >= leafEndPacked)
            {
                docIdsByLeaf[leafIdx] = EMPTY_INT_ARRAY;
                ordinalsByLeaf[leafIdx] = EMPTY_INT_ARRAY;
                continue;
            }

            int to = DummyArrays.BinarySearch(packed, from, packed.Length, leafEndPacked);
            if (to < 0)
            {
                to = -to - 1;
            }

            int count = to - from;
            if (Asserts.Enabled && !(count > 0))
                throw new InvalidOperationException("count>0");
            int[] leafDocs = new int[count];
            int[] leafOrds = new int[count];
            for (int i = 0; i < count; i++)
            {
                long p = packed[from + i];
                leafDocs[i] = (int)(p >>> 32);
                leafOrds[i] = (int)p;
            }

            docIdsByLeaf[leafIdx] = leafDocs;
            ordinalsByLeaf[leafIdx] = leafOrds;
            from = to;
        }

        DummyArrays.Fill(docIdsByLeaf, leafIdx, numLeaves, EMPTY_INT_ARRAY);

        DummyArrays.Fill(ordinalsByLeaf, leafIdx, numLeaves, EMPTY_INT_ARRAY);
        return new PartitionedHits(docIdsByLeaf, ordinalsByLeaf);
    }
}