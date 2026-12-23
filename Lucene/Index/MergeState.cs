using static Lucene.Index.IndexWriter;
using Lucene.Codecs;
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
public class MergeState
{
    /// <summary>
    /// Maps document IDs from old segments to document IDs in the new segment
    /// </summary>
    public readonly DocMap[] docMaps;
    /// <summary>
    /// {@link SegmentInfo} of the newly merged segment.
    /// </summary>
    public readonly Lucene.Index.SegmentInfo segmentInfo;
    /// <summary>
    /// {@link FieldInfos} of the newly merged segment.
    /// </summary>
    public FieldInfos mergeFieldInfos;
    /// <summary>
    /// Stored field producers being merged
    /// </summary>
    public readonly StoredFieldsReader[] storedFieldsReaders;
    /// <summary>
    /// Term vector producers being merged
    /// </summary>
    public readonly TermVectorsReader[] termVectorsReaders;
    /// <summary>
    /// Norms producers being merged
    /// </summary>
    public readonly NormsProducer[] normsProducers;
    /// <summary>
    /// DocValues producers being merged
    /// </summary>
    public readonly DocValuesProducer[] docValuesProducers;
    /// <summary>
    /// FieldInfos being merged
    /// </summary>
    public readonly FieldInfos[] fieldInfos;
    /// <summary>
    /// Live docs for each reader
    /// </summary>
    public readonly Bits[] liveDocs;
    /// <summary>
    /// Postings to merge
    /// </summary>
    public readonly FieldsProducer[] fieldsProducers;
    /// <summary>
    /// Point readers to merge
    /// </summary>
    public readonly PointsReader[] pointsReaders;
    /// <summary>
    /// Vector readers to merge
    /// </summary>
    public readonly KnnVectorsReader[] knnVectorsReaders;
    /// <summary>
    /// Max docs per reader
    /// </summary>
    public readonly int[] maxDocs;
    /// <summary>
    /// InfoStream for debugging messages.
    /// </summary>
    public readonly InfoStream infoStream;
    /// <summary>
    /// Executor for intra merge activity
    /// </summary>
    public readonly Executor intraMergeTaskExecutor;
    /// <summary>
    /// Indicates if the index needs to be sorted *
    /// </summary>
    public bool needsIndexSort;
    /// <summary>
    /// The merge that this state is associated with, or {@code null} if this merge state is not
    /// associated with an {@link IndexWriter} merge (e.g. for addIndexes).
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public readonly MergePolicy.OneMerge oneMerge;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    internal MergeState(IReadOnlyList<CodecReader> readers, Lucene.Index.SegmentInfo segmentInfo, InfoStream infoStream, Executor intraMergeTaskExecutor, MergePolicy.OneMerge oneMerge)
    {
        VerifyIndexSort(readers, segmentInfo);
        this.oneMerge = oneMerge;
        this.infoStream = infoStream;
        int numReaders = readers.Count;
        this.intraMergeTaskExecutor = intraMergeTaskExecutor;
        maxDocs = new int[numReaders];
        fieldsProducers = new FieldsProducer[numReaders];
        normsProducers = new NormsProducer[numReaders];
        storedFieldsReaders = new StoredFieldsReader[numReaders];
        termVectorsReaders = new TermVectorsReader[numReaders];
        docValuesProducers = new DocValuesProducer[numReaders];
        pointsReaders = new PointsReader[numReaders];
        knnVectorsReaders = new KnnVectorsReader[numReaders];
        fieldInfos = new FieldInfos[numReaders];
        liveDocs = new Bits[numReaders];
        int numDocs = 0;
        for (int i = 0; i < numReaders; i++)
        {
            CodecReader reader = readers[i];
            maxDocs[i] = reader.MaxDoc();
            liveDocs[i] = reader.GetLiveDocs();
            fieldInfos[i] = reader.GetFieldInfos();
            normsProducers[i] = reader.GetNormsReader();
            if (normsProducers[i] != null)
            {
                normsProducers[i] = normsProducers[i].GetMergeInstance();
            }

            docValuesProducers[i] = reader.GetDocValuesReader();
            if (docValuesProducers[i] != null)
            {
                docValuesProducers[i] = docValuesProducers[i].GetMergeInstance();
            }

            storedFieldsReaders[i] = reader.GetFieldsReader();
            if (storedFieldsReaders[i] != null)
            {
                storedFieldsReaders[i] = storedFieldsReaders[i].GetMergeInstance();
            }

            termVectorsReaders[i] = reader.GetTermVectorsReader();
            if (termVectorsReaders[i] != null)
            {
                termVectorsReaders[i] = termVectorsReaders[i].GetMergeInstance();
            }

            fieldsProducers[i] = reader.GetPostingsReader();
            if (fieldsProducers[i] != null)
            {
                fieldsProducers[i] = fieldsProducers[i].GetMergeInstance();
            }

            pointsReaders[i] = reader.GetPointsReader();
            if (pointsReaders[i] != null)
            {
                pointsReaders[i] = pointsReaders[i].GetMergeInstance();
            }

            knnVectorsReaders[i] = reader.GetVectorReader();
            if (knnVectorsReaders[i] != null)
            {
                knnVectorsReaders[i] = knnVectorsReaders[i].GetMergeInstance();
            }

            numDocs += reader.NumDocs();
        }

        segmentInfo.SetMaxDoc(numDocs);
        this.segmentInfo = segmentInfo;
        this.docMaps = BuildDocMaps(readers, segmentInfo.GetIndexSort());
    }

    // Remap docIDs around deletions
    private DocMap[] BuildDeletionDocMaps(IReadOnlyList<CodecReader> readers)
    {
        int totalDocs = 0;
        int numReaders = readers.Count;
        DocMap[] docMaps = new DocMap[numReaders];
        for (int i = 0; i < numReaders; i++)
        {
            LeafReader reader = readers[i];
            Bits liveDocs = reader.GetLiveDocs();
            PackedLongValues delDocMap;
            if (liveDocs != null)
            {
                delDocMap = RemoveDeletes(reader.MaxDoc(), liveDocs);
            }
            else
            {
                delDocMap = null;
            }

            int docBase = totalDocs;
            docMaps[i] = ((docID) =>
            {
                if (liveDocs == null)
                {
                    return docBase + docID;
                }
                else if (liveDocs[docID])
                {
                    return docBase + (int)(delDocMap[docID]);
                }
                else
                {
                    return -1;
                }
            });
            totalDocs += reader.NumDocs();
        }

        return docMaps;
    }

    private DocMap[] BuildDocMaps(IReadOnlyList<CodecReader> readers, Sort indexSort)
    {
        if (indexSort == null)
        {
            // no index sort ... we only must map around deletions, and rebase to the merged segment's
            // docID space
            return BuildDeletionDocMaps(readers);
        }
        else
        {
            // do a merge sort of the incoming leaves:
            long t0 = DummySystem.NanoTime();
            DocMap[] result = MultiSorter.Sort(indexSort, readers);
            if (result == null)
            {
                // already sorted so we can switch back to map around deletions
                return BuildDeletionDocMaps(readers);
            }
            else
            {
                needsIndexSort = true;
            }

            long t1 = DummySystem.NanoTime();
            if (infoStream.IsEnabled("SM"))
            {
                infoStream.Message("SM", String.Format(Locale.ROOT, "{0:F2} msec to build merge sorted DocMaps", (t1 - t0) / (double)(TimeUnit.MILLISECONDS.ToNanos(1))));
            }

            return result;
        }
    }

    /// <summary>
    /// Checks if the merge has been aborted, throwing {@link MergePolicy.MergeAbortedException} if so.
    /// This is a no-op if this merge state is not associated with an {@link IndexWriter} merge.
    /// </summary>
    public virtual void CheckAborted()
    {
        if (oneMerge != null)
        {
            oneMerge.CheckAborted();
        }
    }

    private static void VerifyIndexSort(IReadOnlyList<CodecReader> readers, Lucene.Index.SegmentInfo segmentInfo)
    {
        Sort indexSort = segmentInfo.GetIndexSort();
        if (indexSort == null)
        {
            return;
        }

        foreach (CodecReader leaf in readers)
        {
            Sort segmentSort = leaf.GetMetaData().sort;
            if (segmentSort == null || IsCongruentSort(indexSort, segmentSort) == false)
            {
                throw new ArgumentException("index sort mismatch: merged segment has sort=" + indexSort + " but to-be-merged segment has sort=" + (segmentSort == null ? "null" : segmentSort));
            }
        }
    }

    /// <summary>
    /// A map of doc IDs.
    /// </summary>

        /// <summary>
        /// Return the mapped docID or -1 if the given doc is not mapped.
        /// </summary>
        public delegate int DocMap(int docID);
      

    internal static PackedLongValues RemoveDeletes(int maxDoc, Bits liveDocs)
    {
        PackedLongValues.Builder docMapBuilder = PackedLongValues.MonotonicBuilder(PackedInts.COMPACT);
        int del = 0;
        for (int i = 0; i < maxDoc; ++i)
        {
            docMapBuilder.Add(i - del);
            if (liveDocs[i] == false)
            {
                ++del;
            }
        }

        return docMapBuilder.Build();
    }

    /// <summary>
    /// Create a new merge instance.
    /// </summary>
    public MergeState(DocMap[] docMaps, Lucene.Index.SegmentInfo segmentInfo, FieldInfos mergeFieldInfos, StoredFieldsReader[] storedFieldsReaders, TermVectorsReader[] termVectorsReaders, NormsProducer[] normsProducers, DocValuesProducer[] docValuesProducers, FieldInfos[] fieldInfos, Bits[] liveDocs, FieldsProducer[] fieldsProducers, PointsReader[] pointsReaders, KnnVectorsReader[] knnVectorsReaders, int[] maxDocs, InfoStream infoStream, Executor intraMergeTaskExecutor, bool needsIndexSort, MergePolicy.OneMerge oneMerge)
    {
        this.docMaps = docMaps;
        this.segmentInfo = segmentInfo;
        this.mergeFieldInfos = mergeFieldInfos;
        this.storedFieldsReaders = storedFieldsReaders;
        this.termVectorsReaders = termVectorsReaders;
        this.normsProducers = normsProducers;
        this.docValuesProducers = docValuesProducers;
        this.fieldInfos = fieldInfos;
        this.liveDocs = liveDocs;
        this.fieldsProducers = fieldsProducers;
        this.pointsReaders = pointsReaders;
        this.knnVectorsReaders = knnVectorsReaders;
        this.maxDocs = maxDocs;
        this.infoStream = infoStream;
        this.intraMergeTaskExecutor = intraMergeTaskExecutor;
        this.needsIndexSort = needsIndexSort;
        this.oneMerge = oneMerge;
    }
}