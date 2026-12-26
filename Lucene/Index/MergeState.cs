using Lucene.Codecs;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Packed;
using static Lucene.Index.IndexWriter;

namespace Lucene.Index;

/// <summary>
/// Holds common state used during segment merging.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class MergeState
{
    /// <summary>
    /// Maps document IDs from old segments to document IDs in the new segment
    /// </summary>
    public readonly DocMap[] DocMaps;
    /// <summary>
    /// <see cref="SegmentInfo"/> of the newly merged segment.
    /// </summary>
    public readonly SegmentInfo SegmentInfo;
    /// <summary>
    /// <see cref="FieldInfos"/> of the newly merged segment.
    /// </summary>
    public FieldInfos MergeFieldInfos;
    /// <summary>
    /// Stored field producers being merged
    /// </summary>
    public readonly StoredFieldsReader[] StoredFieldsReaders;
    /// <summary>
    /// Term vector producers being merged
    /// </summary>
    public readonly TermVectorsReader[] TermVectorsReaders;
    /// <summary>
    /// Norms producers being merged
    /// </summary>
    public readonly NormsProducer[] NormsProducers;
    /// <summary>
    /// DocValues producers being merged
    /// </summary>
    public readonly DocValuesProducer[] DocValuesProducers;
    /// <summary>
    /// FieldInfos being merged
    /// </summary>
    public readonly FieldInfos[] FieldInfos;
    /// <summary>
    /// Live docs for each reader
    /// </summary>
    public readonly IBits[] LiveDocs;
    /// <summary>
    /// Postings to merge
    /// </summary>
    public readonly FieldsProducer[] FieldsProducers;
    /// <summary>
    /// Point readers to merge
    /// </summary>
    public readonly PointsReader[] PointsReaders;
    /// <summary>
    /// Vector readers to merge
    /// </summary>
    public readonly KnnVectorsReader[] KnnVectorsReaders;
    /// <summary>
    /// Max docs per reader
    /// </summary>
    public readonly int[] MaxDocs;
    /// <summary>
    /// InfoStream for debugging messages.
    /// </summary>
    public readonly InfoStream InfoStream;
    /// <summary>
    /// TaskScheduler for intra-merge activity.
    /// </summary>
    public readonly TaskScheduler IntraMergeTaskScheduler;
    /// <summary>
    /// Indicates if the index needs to be sorted *
    /// </summary>
    public bool NeedsIndexSort;
    /// <summary>
    /// The merge that this state is associated with, or <c>null</c> if this merge state is not
    /// associated with an <see cref="IndexWriter"/> merge (e.g. for addIndexes).
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public readonly MergePolicy.OneMerge OneMerge;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    internal MergeState(IReadOnlyList<CodecReader> readers, SegmentInfo segmentInfo, InfoStream infoStream, TaskScheduler intraMergeTaskScheduler, MergePolicy.OneMerge oneMerge)
    {
        VerifyIndexSort(readers, segmentInfo);
        this.OneMerge = oneMerge;
        this.InfoStream = infoStream;
        int numReaders = readers.Count;
        this.IntraMergeTaskScheduler = intraMergeTaskScheduler;
        MaxDocs = new int[numReaders];
        FieldsProducers = new FieldsProducer[numReaders];
        NormsProducers = new NormsProducer[numReaders];
        StoredFieldsReaders = new StoredFieldsReader[numReaders];
        TermVectorsReaders = new TermVectorsReader[numReaders];
        DocValuesProducers = new DocValuesProducer[numReaders];
        PointsReaders = new PointsReader[numReaders];
        KnnVectorsReaders = new KnnVectorsReader[numReaders];
        FieldInfos = new FieldInfos[numReaders];
        LiveDocs = new IBits[numReaders];
        int numDocs = 0;
        for (int i = 0; i < numReaders; i++)
        {
            CodecReader reader = readers[i];
            MaxDocs[i] = reader.MaxDoc;
            LiveDocs[i] = reader.LiveDocs;
            FieldInfos[i] = reader.FieldInfos;
            NormsProducers[i] = reader.NormsReader;
            if (NormsProducers[i] != null)
            {
                NormsProducers[i] = NormsProducers[i].GetMergeInstance();
            }

            DocValuesProducers[i] = reader.DocValuesReader;
            if (DocValuesProducers[i] != null)
            {
                DocValuesProducers[i] = DocValuesProducers[i].GetMergeInstance();
            }

            StoredFieldsReaders[i] = reader.FieldsReader;
            if (StoredFieldsReaders[i] != null)
            {
                StoredFieldsReaders[i] = StoredFieldsReaders[i].GetMergeInstance();
            }

            TermVectorsReaders[i] = reader.TermVectorsReader;
            if (TermVectorsReaders[i] != null)
            {
                TermVectorsReaders[i] = TermVectorsReaders[i].GetMergeInstance();
            }

            FieldsProducers[i] = reader.PostingsReader;
            if (FieldsProducers[i] != null)
            {
                FieldsProducers[i] = FieldsProducers[i].GetMergeInstance();
            }

            PointsReaders[i] = reader.PointsReader;
            if (PointsReaders[i] != null)
            {
                PointsReaders[i] = PointsReaders[i].GetMergeInstance();
            }

            KnnVectorsReaders[i] = reader.VectorReader;
            if (KnnVectorsReaders[i] != null)
            {
                KnnVectorsReaders[i] = KnnVectorsReaders[i].GetMergeInstance();
            }

            numDocs += reader.NumDocs;
        }

        segmentInfo.MaxDoc = numDocs;
        this.SegmentInfo = segmentInfo;
        this.DocMaps = BuildDocMaps(readers, segmentInfo.IndexSort);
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
            IBits liveDocs = reader.LiveDocs;
            PackedLongValues delDocMap;
            if (liveDocs != null)
            {
                delDocMap = RemoveDeletes(reader.MaxDoc, liveDocs);
            }
            else
            {
                delDocMap = null;
            }

            int docBase = totalDocs;
            docMaps[i] = (docID) =>
            {
                if (liveDocs == null)
                {
                    return docBase + docID;
                }
                else if (liveDocs[docID])
                {
                    return docBase + (int)delDocMap[docID];
                }
                else
                {
                    return -1;
                }
            };
            totalDocs += reader.NumDocs;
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
            long t0 = JavaSystem.NanoTime();
            DocMap[] result = MultiSorter.Sort(indexSort, readers);
            if (result == null)
            {
                // already sorted so we can switch back to map around deletions
                return BuildDeletionDocMaps(readers);
            }
            else
            {
                NeedsIndexSort = true;
            }

            long t1 = JavaSystem.NanoTime();
            if (InfoStream.IsEnabled("SM"))
            {
                InfoStream.Message("SM", String.Format(Locale.Root, "{0:F2} msec to build merge sorted DocMaps", (t1 - t0) / (double)TimeUnit.Milliseconds.ToNanos(1)));
            }

            return result;
        }
    }

    /// <summary>
    /// Checks if the merge has been aborted, throwing <see cref="Lucene.Index.MergePolicy.MergeAbortedException"/> if so.
    /// This is a no-op if this merge state is not associated with an <see cref="IndexWriter"/> merge.
    /// </summary>
    public virtual void CheckAborted()
    {
        if (OneMerge != null)
        {
            OneMerge.CheckAborted();
        }
    }

    private static void VerifyIndexSort(IReadOnlyList<CodecReader> readers, SegmentInfo segmentInfo)
    {
        Sort indexSort = segmentInfo.IndexSort;
        if (indexSort == null)
        {
            return;
        }

        foreach (CodecReader leaf in readers)
        {
            Sort segmentSort = leaf.MetaData.Sort;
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

    internal static PackedLongValues RemoveDeletes(int maxDoc, IBits liveDocs)
    {
        PackedLongValues.Builder docMapBuilder = PackedLongValues.MonotonicBuilder(PackedInts.Compact);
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
    public MergeState(DocMap[] docMaps, SegmentInfo segmentInfo, FieldInfos mergeFieldInfos, StoredFieldsReader[] storedFieldsReaders, TermVectorsReader[] termVectorsReaders, NormsProducer[] normsProducers, DocValuesProducer[] docValuesProducers, FieldInfos[] fieldInfos, IBits[] liveDocs, FieldsProducer[] fieldsProducers, PointsReader[] pointsReaders, KnnVectorsReader[] knnVectorsReaders, int[] maxDocs, InfoStream infoStream, TaskScheduler intraMergeTaskScheduler, bool needsIndexSort, MergePolicy.OneMerge oneMerge)
    {
        this.DocMaps = docMaps;
        this.SegmentInfo = segmentInfo;
        this.MergeFieldInfos = mergeFieldInfos;
        this.StoredFieldsReaders = storedFieldsReaders;
        this.TermVectorsReaders = termVectorsReaders;
        this.NormsProducers = normsProducers;
        this.DocValuesProducers = docValuesProducers;
        this.FieldInfos = fieldInfos;
        this.LiveDocs = liveDocs;
        this.FieldsProducers = fieldsProducers;
        this.PointsReaders = pointsReaders;
        this.KnnVectorsReaders = knnVectorsReaders;
        this.MaxDocs = maxDocs;
        this.InfoStream = infoStream;
        this.IntraMergeTaskScheduler = intraMergeTaskScheduler;
        this.NeedsIndexSort = needsIndexSort;
        this.OneMerge = oneMerge;
    }
}
