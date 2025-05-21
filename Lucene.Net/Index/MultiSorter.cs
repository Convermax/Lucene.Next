using static Org.Apache.Lucene.Index.MergeState;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Index;
internal sealed class MultiSorter
{
    /// <summary>
    /// Does a merge sort of the leaves of the incoming reader, returning {@link DocMap} to map each
    /// leaf's documents into the merged segment. The documents for each incoming leaf reader must
    /// already be sorted by the same sort! Returns null if the merge sort is not needed (segments are
    /// already in index sort order).
    /// </summary>
    internal static MergeState.DocMap[] Sort(Sort sort, IList<CodecReader> readers)
    {
        SortField[] fields = sort.GetSort();
        IndexSorter.ComparableProvider[][] comparables = new IndexSorter.ComparableProvider[fields.Length][];
        int[] reverseMuls = new int[fields.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            Org.Apache.Lucene.Index.IndexSorter sorter = fields[i].GetIndexSorter();
            if (sorter == null)
            {
                throw new ArgumentException("Cannot use sort field " + fields[i] + " for index sorting");
            }

            comparables[i] = sorter.GetComparableProviders(readers);
            for (int j = 0; j < readers.Count; j++)
            {
                CodecReader codecReader = readers[j];
                FieldInfos fieldInfos = codecReader.GetFieldInfos();
                LeafMetaData metaData = codecReader.GetMetaData();
                if (metaData.HasBlocks() && fieldInfos.GetParentField() != null)
                {
                    NumericDocValues parentDocs = codecReader.GetNumericDocValues(fieldInfos.GetParentField());
                    if (!(parentDocs != null))
                        Debug.Fail("parent field: " + fieldInfos.GetParentField() + " must be present if index sorting is used with blocks");
                    Org.Apache.Lucene.Util.BitSet parents = BitSet.Of(parentDocs, codecReader.MaxDoc());
                    IndexSorter.ComparableProvider[] providers = comparables[i];
                    IndexSorter.ComparableProvider provider = providers[j];
                    providers[j] = ((docId) => provider.GetAsComparableLong(parents.NextSetBit(docId)));
                }

                if (metaData.HasBlocks() && fieldInfos.GetParentField() == null && metaData.CreatedVersionMajor() >= Version.LUCENE_10_0_0.major)
                {
                    throw new Org.Apache.Lucene.Index.CorruptIndexException("parent field is not set but the index has blocks and uses index sorting. indexCreatedVersionMajor: " + metaData.CreatedVersionMajor(), "IndexingChain");
                }
            }

            reverseMuls[i] = fields[i].GetReverse() ? -1 : 1;
        }

        int leafCount = readers.Count;
        PriorityQueue<LeafAndDocID> queue = new AnonymousPriorityQueue(leafCount, comparables, reverseMuls);
        PackedLongValues.Builder[] builders = new PackedLongValues.Builder[leafCount];
        for (int i = 0; i < leafCount; i++)
        {
            CodecReader reader = readers[i];
            LeafAndDocID leaf = new LeafAndDocID(i, reader.GetLiveDocs(), reader.MaxDoc(), comparables.Length);
            for (int j = 0; j < comparables.Length; j++)
            {
                leaf.valuesAsComparableLongs[j] = comparables[j][i].GetAsComparableLong(leaf.docID);
            }

            queue.Add(leaf);
            builders[i] = PackedLongValues.MonotonicBuilder(PackedInts.COMPACT);
        }

        // merge sort:
        int mappedDocID = 0;
        int lastReaderIndex = 0;
        bool isSorted = true;
        while (queue.Count() != 0)
        {
            LeafAndDocID top = queue.Top();
            if (lastReaderIndex > top.readerIndex)
            {
                // merge sort is needed
                isSorted = false;
            }

            lastReaderIndex = top.readerIndex;
            builders[top.readerIndex].Add(mappedDocID);
            if (top.liveDocs == null || top.liveDocs[top.docID])
            {
                mappedDocID++;
            }

            top.docID++;
            if (top.docID < top.maxDoc)
            {
                for (int j = 0; j < comparables.Length; j++)
                {
                    top.valuesAsComparableLongs[j] = comparables[j][top.readerIndex].GetAsComparableLong(top.docID);
                }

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

    private sealed class AnonymousPriorityQueue : PriorityQueue<LeafAndDocID>
    {
        public override bool LessThan(LeafAndDocID a, LeafAndDocID b)
        {
            for (int i = 0; i < comparables.length; i++)
            {
                int cmp = Long.Compare(a.valuesAsComparableLongs[i], b.valuesAsComparableLongs[i]);
                if (cmp != 0)
                {
                    return reverseMuls[i] * cmp < 0;
                }
            }

            // tie-break by docID natural order:
            if (a.readerIndex != b.readerIndex)
            {
                return a.readerIndex < b.readerIndex;
            }
            else
            {
                return a.docID < b.docID;
            }
        }

        private readonly int leafCount;
        private readonly IndexSorter.ComparableProvider[][] comparables;
        private readonly int[] reverseMuls;
        public AnonymousPriorityQueue(int leafCount, IndexSorter.ComparableProvider[][] comparables, int[] reverseMuls) : base(leafCount)
        {
            this.leafCount = leafCount;
            this.comparables = comparables;
            this.reverseMuls = reverseMuls;
        }
    }

    private class LeafAndDocID
    {
        internal readonly int readerIndex;
        internal readonly Bits liveDocs;
        internal readonly int maxDoc;
        internal readonly long[] valuesAsComparableLongs;
        internal int docID;
        public LeafAndDocID(int readerIndex, Bits liveDocs, int maxDoc, int numComparables)
        {
            this.readerIndex = readerIndex;
            this.liveDocs = liveDocs;
            this.maxDoc = maxDoc;
            this.valuesAsComparableLongs = new long[numComparables];
        }
    }
}
