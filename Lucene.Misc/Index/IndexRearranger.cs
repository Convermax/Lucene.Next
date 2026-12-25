using Lucene.Index;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Misc.Index;

/// <summary>
/// <para>
/// Copy and rearrange index according to document selectors, from input dir to output dir. Length of
/// documentSelectors determines how many segments there will be.
/// </para>
/// <para>
/// Rearranging works in 3 steps: 1. Assume all docs in the original index are live and create the
/// rearranged index using the segment selectors. 2. Go through the rearranged index and apply
/// deletes requested by the deletes selector. 3. Reorder the segments to match the order of the
/// selectors and check the validity of the rearranged index.
/// </para>
/// <para>
/// NB: You can't produce segments that only contain deletes. If you select all documents in a
/// segment for deletion, the entire segment will be discarded.
/// </para>
/// <para>
/// Example use case: You are testing search performance after a change to indexing. You can index
/// the same content using the old and new indexers and then rearrange one of them to the shape of
/// the other. Using rearrange will give more accurate measurements, since you will not be
/// introducing noise from index geometry.
/// </para>
/// <para>
/// TODO: another possible (faster) approach to do this is to manipulate FlushPolicy and
/// MergePolicy at indexing time to create small desired segments first and merge them accordingly
/// for details please see: https://markmail.org/message/lbtdntclpnocmfuf
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class IndexRearranger
{
    protected readonly Directory input, output;
    protected readonly IndexWriterConfig config;
    // Each of these selectors will produce a segment in the rearranged index.
    // The segments will appear in the index in the order of the selectors that produced them.
    protected readonly IList<IDocumentSelector> segmentSelectors;
    // Documents selected here will be marked for deletion in the rearranged index, but not merged
    // away.
    protected readonly IDocumentSelector deletedDocsSelector;
    /// <summary>
    /// All args constructor
    /// </summary>
    /// <param name = "input">input dir</param>
    /// <param name = "output">output dir</param>
    /// <param name = "config">index writer config</param>
    /// <param name = "segmentSelectors">specify which documents are desired in the rearranged index segments;
    ///     each selector corresponds to one segment</param>
    /// <param name = "deletedDocsSelector">specify which documents are to be marked for deletion in the
    ///     rearranged index; this selector should be thread-safe</param>
    public IndexRearranger(Directory input, Directory output, IndexWriterConfig config, IList<IDocumentSelector> segmentSelectors, IDocumentSelector deletedDocsSelector)
    {
        this.input = input;
        this.output = output;
        this.config = config;
        this.segmentSelectors = segmentSelectors;
        this.deletedDocsSelector = deletedDocsSelector;
    }

    /// <summary>
    /// Constructor with no deletes to apply
    /// </summary>
    public IndexRearranger(Directory input, Directory output, IndexWriterConfig config, IList<IDocumentSelector> segmentSelectors) : this(input, output, config, segmentSelectors, null)
    {
    }

    public virtual void Execute()
    {
        ExecutorService executor = Executors.NewFixedThreadPool(Math.Min(Runtime.GetRuntime().AvailableProcessors(), segmentSelectors.Count), new NamedThreadFactory("rearranger"));
        IndexWriterConfig createSegmentsConfig = new IndexWriterConfig(config.GetAnalyzer());
        IndexWriterConfig applyDeletesConfig = new IndexWriterConfig(config.GetAnalyzer());
        // Do not merge - each addIndexes call creates one segment
        createSegmentsConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
        applyDeletesConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
        using (IndexWriter writer = new IndexWriter(output, createSegmentsConfig))
        using (IndexReader reader = DirectoryReader.Open(input))
        {
            CreateRearrangedIndex(writer, reader, segmentSelectors, executor);
        }

        FinalizeRearrange(output, segmentSelectors);
        using (IndexWriter writer = new IndexWriter(output, applyDeletesConfig))
        using (IndexReader reader = DirectoryReader.Open(writer))
        {
            ApplyDeletes(writer, reader, deletedDocsSelector, executor);
        }

        executor.Shutdown();
    }

    /// <summary>
    /// Place segments in the order of their respective selectors and ensure the rearrange was
    /// performed correctly.
    /// </summary>
    private static void FinalizeRearrange(Directory output, IList<IDocumentSelector> segmentSelectors)
    {
        IList<SegmentCommitInfo> ordered = new List<SegmentCommitInfo>();
        using (IndexReader reader = DirectoryReader.Open(output))
        {
            foreach (IDocumentSelector ds in segmentSelectors)
            {
                int foundLeaf = -1;
                foreach (LeafReaderContext context in reader.Leaves())
                {
                    SegmentReader sr = (SegmentReader)context.Reader();
                    int docFound = ds.GetFilteredDocs(sr).NextSetBit(0);
                    if (docFound != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        // Each document can be mapped to one segment at most
                        if (foundLeaf != -1)
                        {
                            throw new InvalidOperationException("Document selector " + ds + " has matched more than 1 segments. Matched segments order: " + foundLeaf + ", " + context.ord);
                        }

                        foundLeaf = context.ord;
                        ordered.Add(sr.GetSegmentInfo());
                    }
                }

                if (Asserts.Enabled && !(foundLeaf != -1))
                    throw new InvalidOperationException("foundLeaf!=-1");
            }
        }

        SegmentInfos sis = SegmentInfos.ReadLatestCommit(output);
        sis.Clear();
        sis.AddAll(ordered);
        sis.Commit(output);
    }

    /// <summary>
    /// Create the rearranged index as described by the segment selectors. Assume all documents in the
    /// original index are live.
    /// </summary>
    private static void CreateRearrangedIndex(IndexWriter writer, IndexReader reader, IList<IDocumentSelector> selectors, ExecutorService executor)
    {
        List<IFuture<JavaVoid>> futures = new List<IFuture<JavaVoid>>();
        foreach (IDocumentSelector selector in selectors)
        {
            Action addSegment = () =>
            {
                AddOneSegment(writer, reader, selector);
            };
            futures.Add(executor.Submit(addSegment));
        }

        foreach (IFuture<JavaVoid> future in futures)
        {
            future.Get();
        }
    }

    private static void AddOneSegment(IndexWriter writer, IndexReader reader, IDocumentSelector selector)
    {
        CodecReader[] readers = new CodecReader[reader.Leaves().Count];
        foreach (LeafReaderContext context in reader.Leaves())
        {
            readers[context.ord] = new DocSelectorFilteredCodecReader((CodecReader)context.Reader(), selector);
        }

        writer.AddIndexes(readers);
    }

    private static void ApplyDeletes(IndexWriter writer, IndexReader reader, IDocumentSelector selector, ExecutorService executor)
    {
        if (selector == null)
        {
            // There are no deletes to be applied
            return;
        }

        List<IFuture<JavaVoid>> futures = new List<IFuture<JavaVoid>>();
        foreach (LeafReaderContext context in reader.Leaves())
        {
            Action applyDeletesToSegment = () =>
            {
                ApplyDeletesToOneSegment(writer, (CodecReader)context.Reader(), selector);
            };
            futures.Add(executor.Submit(applyDeletesToSegment));
        }

        foreach (IFuture<JavaVoid> future in futures)
        {
            future.Get();
        }
    }

    private static void ApplyDeletesToOneSegment(IndexWriter writer, CodecReader segmentReader, IDocumentSelector selector)
    {
        IBits deletedDocs = selector.GetFilteredDocs(segmentReader);
        for (int docid = 0; docid < segmentReader.MaxDoc(); ++docid)
        {
            if (deletedDocs[docid])
            {
                if (writer.TryDeleteDocument(segmentReader, docid) == -1)
                {
                    throw new InvalidOperationException("tryDeleteDocument has failed. This should never happen, since merging is disabled.");
                }
            }
        }
    }

    private class DocSelectorFilteredCodecReader : FilterCodecReader
    {
        internal BitSet filteredLiveDocs;
        internal int numDocs;
        public DocSelectorFilteredCodecReader(CodecReader @in, IDocumentSelector selector) : base(@in)
        {
            filteredLiveDocs = selector.GetFilteredDocs(@in);
            numDocs = filteredLiveDocs.Cardinality();
        }

        public override int NumDocs()
        {
            return numDocs;
        }

        public override IBits GetLiveDocs()
        {
            return filteredLiveDocs;
        }

        public override ICacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override ICacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }

    /// <summary>
    /// Select document within a CodecReader
    /// </summary>
    public interface IDocumentSelector
    {
        BitSet GetFilteredDocs(CodecReader reader);
    }
}
