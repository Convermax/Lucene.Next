using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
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

namespace Lucene.Misc.Index;
public class IndexRearranger
{
    protected readonly Lucene.Store.Directory input, output;
    protected readonly Lucene.Index.IndexWriterConfig config;
    // Each of these selectors will produce a segment in the rearranged index.
    // The segments will appear in the index in the order of the selectors that produced them.
    protected readonly IList<DocumentSelector> segmentSelectors;
    // Documents selected here will be marked for deletion in the rearranged index, but not merged
    // away.
    protected readonly DocumentSelector deletedDocsSelector;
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
    public IndexRearranger(Lucene.Store.Directory input, Lucene.Store.Directory output, Lucene.Index.IndexWriterConfig config, IList<DocumentSelector> segmentSelectors, DocumentSelector deletedDocsSelector)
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
    public IndexRearranger(Lucene.Store.Directory input, Lucene.Store.Directory output, Lucene.Index.IndexWriterConfig config, IList<DocumentSelector> segmentSelectors) : this(input, output, config, segmentSelectors, null)
    {
    }

    public virtual void Execute()
    {
        ExecutorService executor = Executors.NewFixedThreadPool(Math.Min(Runtime.GetRuntime().AvailableProcessors(), segmentSelectors.Count), new NamedThreadFactory("rearranger"));
        Lucene.Index.IndexWriterConfig createSegmentsConfig = new Lucene.Index.IndexWriterConfig(config.GetAnalyzer());
        Lucene.Index.IndexWriterConfig applyDeletesConfig = new Lucene.Index.IndexWriterConfig(config.GetAnalyzer());
        // Do not merge - each addIndexes call creates one segment
        createSegmentsConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
        applyDeletesConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(output, createSegmentsConfig))
        using (IndexReader reader = DirectoryReader.Open(input))
        {
            CreateRearrangedIndex(writer, reader, segmentSelectors, executor);
        }

        FinalizeRearrange(output, segmentSelectors);
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(output, applyDeletesConfig))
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
    private static void FinalizeRearrange(Lucene.Store.Directory output, IList<DocumentSelector> segmentSelectors)
    {
        IList<SegmentCommitInfo> ordered = new List<SegmentCommitInfo>();
        using (IndexReader reader = DirectoryReader.Open(output))
        {
            foreach (DocumentSelector ds in segmentSelectors)
            {
                int foundLeaf = -1;
                foreach (LeafReaderContext context in reader.Leaves())
                {
                    SegmentReader sr = (SegmentReader)(context.Reader());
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
    private static void CreateRearrangedIndex(Lucene.Index.IndexWriter writer, IndexReader reader, IList<DocumentSelector> selectors, ExecutorService executor)
    {
        List<Future<DummyVoid>> futures = new List<Future<DummyVoid>>();
        foreach (DocumentSelector selector in selectors)
        {
            Action addSegment = (() =>
            {
                AddOneSegment(writer, reader, selector);
            });
            futures.Add(executor.Submit(addSegment));
        }

        foreach (Future<DummyVoid> future in futures)
        {
            future.Get();
        }
    }

    private static void AddOneSegment(Lucene.Index.IndexWriter writer, IndexReader reader, DocumentSelector selector)
    {
        CodecReader[] readers = new CodecReader[reader.Leaves().Count];
        foreach (LeafReaderContext context in reader.Leaves())
        {
            readers[context.ord] = new DocSelectorFilteredCodecReader((CodecReader)(context.Reader()), selector);
        }

        writer.AddIndexes(readers);
    }

    private static void ApplyDeletes(Lucene.Index.IndexWriter writer, IndexReader reader, DocumentSelector selector, ExecutorService executor)
    {
        if (selector == null)
        {
            // There are no deletes to be applied
            return;
        }

        List<Future<DummyVoid>> futures = new List<Future<DummyVoid>>();
        foreach (LeafReaderContext context in reader.Leaves())
        {
            Action applyDeletesToSegment = (() =>
            {
                ApplyDeletesToOneSegment(writer, (CodecReader)(context.Reader()), selector);
            });
            futures.Add(executor.Submit(applyDeletesToSegment));
        }

        foreach (Future<DummyVoid> future in futures)
        {
            future.Get();
        }
    }

    private static void ApplyDeletesToOneSegment(Lucene.Index.IndexWriter writer, CodecReader segmentReader, DocumentSelector selector)
    {
        Bits deletedDocs = selector.GetFilteredDocs(segmentReader);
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
        internal Lucene.Util.BitSet filteredLiveDocs;
        internal int numDocs;
        public DocSelectorFilteredCodecReader(CodecReader @in, DocumentSelector selector) : base(@in)
        {
            filteredLiveDocs = selector.GetFilteredDocs(@in);
            numDocs = filteredLiveDocs.Cardinality();
        }

        public override int NumDocs()
        {
            return numDocs;
        }

        public override Bits GetLiveDocs()
        {
            return filteredLiveDocs;
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return @in.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }

    /// <summary>
    /// Select document within a CodecReader
    /// </summary>
    public interface DocumentSelector
    {
        Lucene.Util.BitSet GetFilteredDocs(CodecReader reader);
    }
}