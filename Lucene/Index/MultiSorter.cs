using static Lucene.Index.MergeState;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Packed;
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
internal sealed class MultiSorter
{
    /// <summary>
    /// Does a merge sort of the leaves of the incoming reader, returning {@link DocMap} to map each
    /// leaf's documents into the merged segment. The documents for each incoming leaf reader must
    /// already be sorted by the same sort! Returns null if the merge sort is not needed (segments are
    /// already in index sort order).
    /// </summary>
    internal static MergeState.DocMap[] Sort(Sort sort, IReadOnlyList<CodecReader> readers)
    {
        SortField[] fields = sort.GetSort();
        int leafCount = readers.Count;
        // Per-reader parent bitset (used when index sorting with document blocks). Shared across all
        // sort fields; null when the reader does not use blocks. A document's sort value is the value
        // of
        // the parent (last) document of its block.
        Lucene.Util.BitSet[] parents = new Lucene.Util.BitSet[leafCount];
        for (int j = 0; j < leafCount; j++)
        {
            CodecReader codecReader = readers[j];
            FieldInfos fieldInfos = codecReader.GetFieldInfos();
            LeafMetaData metaData = codecReader.GetMetaData();
            if (metaData.hasBlocks && fieldInfos.GetParentField() != null)
            {
                NumericDocValues parentDocs = codecReader.GetNumericDocValues(fieldInfos.GetParentField());
                if (Asserts.Enabled && !(parentDocs != null))
                    throw new InvalidOperationException("parent field: " + fieldInfos.GetParentField() + " must be present if index sorting is used with blocks");
                parents[j] = Lucene.Util.BitSet.Of(parentDocs, codecReader.MaxDoc());
            }

            if (metaData.hasBlocks && fieldInfos.GetParentField() == null && metaData.createdVersionMajor >= Lucene.Util.Version.LUCENE_10_0_0.major)
            {
                throw new Lucene.Index.CorruptIndexException("parent field is not set but the index has blocks and uses index sorting. indexCreatedVersionMajor: " + metaData.createdVersionMajor, "IndexingChain");
            }
        }

        IndexSorter.ComparableValues[] comparables = new IndexSorter.ComparableValues[fields.Length];
        int[] reverseMuls = new int[fields.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            Lucene.Index.IndexSorter sorter = fields[i].GetIndexSorter();
            if (sorter == null)
            {
                throw new ArgumentException("Cannot use sort field " + fields[i] + " for index sorting");
            }

            comparables[i] = sorter.GetComparableValues(readers);
            reverseMuls[i] = fields[i].GetReverse() ? -1 : 1;
        }

        PriorityQueue<LeafAndDocID> queue = PriorityQueue<LeafAndDocID>.UsingComparator(leafCount, WrapperUtils.Create<LeafAndDocID>((((a, b) =>
        {
            for (int i = 0; i < comparables.Length; i++)
            {
                int cmp = comparables[i].Compare(a.readerIndex, b.readerIndex);
                if (cmp != 0)
                {
                    return reverseMuls[i] * cmp;
                }
            }

            return 0;
        }))).ThenComparingInt<LeafAndDocID>(((ld) => ld.readerIndex)).ThenComparingInt<LeafAndDocID>(((ld) => ld.docID)));
        PackedLongValues.Builder[] builders = new PackedLongValues.Builder[leafCount];
        for (int i = 0; i < leafCount; i++)
        {
            builders[i] = PackedLongValues.MonotonicBuilder(PackedInts.COMPACT);
        }

        // Only live documents take part in the ordering. A deleted document keeps its slot in the
        // reader's doc map (the builder must see every doc id, in order) but never enters the queue.
        // Its sort value may be missing rather than merely irrelevant: a range-restricted merge input
        // hides the values of the documents outside its range, and letting those documents compete
        // sorts them as "missing", which can make the concatenation look sorted while the live
        // documents are not.
        int mappedDocID = 0;
        for (int i = 0; i < leafCount; i++)
        {
            CodecReader reader = readers[i];
            LeafAndDocID leaf = new LeafAndDocID(i, reader.GetLiveDocs(), reader.MaxDoc());
            SkipDeleted(leaf, builders[i], mappedDocID);
            if (leaf.docID < leaf.maxDoc)
            {
                SetComparableValues(comparables, parents[i], i, leaf.docID);
                queue.Add(leaf);
            }
        }

        // merge sort:
        int lastReaderIndex = 0;
        bool isSorted = true;
        while (queue.Size() != 0)
        {
            LeafAndDocID top = queue.Top();
            if (lastReaderIndex > top.readerIndex)
            {
                // merge sort is needed
                isSorted = false;
            }

            lastReaderIndex = top.readerIndex;
            builders[top.readerIndex].Add(mappedDocID);
            mappedDocID++;

            top.docID++;
            SkipDeleted(top, builders[top.readerIndex], mappedDocID);
            if (top.docID < top.maxDoc)
            {
                SetComparableValues(comparables, parents[top.readerIndex], top.readerIndex, top.docID);
                queue.UpdateTop();
            }
            else
            {
                queue.Pop();
            }
        }

        if (isSorted)
        {
            return null;
        }

        MergeState.DocMap[] docMaps = new MergeState.DocMap[leafCount];
        for (int i = 0; i < leafCount; i++)
        {
            PackedLongValues remapped = builders[i].Build();
            Bits liveDocs = readers[i].GetLiveDocs();
            docMaps[i] = ((docID) =>
            {
                if (liveDocs == null || liveDocs[docID])
                {
                    return (int)(remapped[docID]);
                }
                else
                {
                    return -1;
                }
            });
        }

        return docMaps;
    }

    /// <summary>
    /// Caches, for every sort field, the value of the given document of the given segment so that the
    /// priority queue can compare it. When the segment uses document blocks, the value of the parent
    /// (last) document of {@code docID}'s block is used instead.
    /// </summary>
    private static void SetComparableValues(IndexSorter.ComparableValues[] comparables, Lucene.Util.BitSet parents, int readerIndex, int docID)
    {
        int effectiveDocID = parents == null ? docID : parents.NextSetBit(docID);
        foreach (IndexSorter.ComparableValues comparable in comparables)
        {
            comparable.SetTopValue(readerIndex, effectiveDocID);
        }
    }

    /// <summary>
    /// Advances {@code leaf} past deleted documents, giving each a doc-map slot so that the builder
    /// stays dense and monotonic. Deleted documents are mapped to -1 by the returned doc maps, so the
    /// value recorded here is never read.
    /// </summary>
    private static void SkipDeleted(LeafAndDocID leaf, PackedLongValues.Builder builder, int mappedDocID)
    {
        if (leaf.liveDocs == null)
        {
            return;
        }
        while (leaf.docID < leaf.maxDoc && leaf.liveDocs.Get(leaf.docID) == false)
        {
            builder.Add(mappedDocID);
            leaf.docID++;
        }
    }

    private class LeafAndDocID
    {
        internal readonly int readerIndex;
        internal readonly Bits liveDocs;
        internal readonly int maxDoc;
        internal int docID;
        public LeafAndDocID(int readerIndex, Bits liveDocs, int maxDoc)
        {
            this.readerIndex = readerIndex;
            this.liveDocs = liveDocs;
            this.maxDoc = maxDoc;
        }
    }
}
