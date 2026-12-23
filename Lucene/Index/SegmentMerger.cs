using Lucene.Codecs;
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
using System.Runtime.CompilerServices;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Index;
internal sealed class SegmentMerger
{
    private readonly Lucene.Store.Directory directory;
    private readonly Codec codec;
    private readonly Lucene.Store.IOContext context;
    internal readonly MergeState mergeState;
    private readonly FieldInfos.Builder fieldInfosBuilder;
    internal readonly ThreadWrapper mergeStateCreationThread;
    // note, just like in codec apis Directory 'dir' is NOT the same as segmentInfo.dir!!
    internal SegmentMerger(IReadOnlyList<CodecReader> readers, Lucene.Index.SegmentInfo segmentInfo, InfoStream infoStream, Lucene.Store.Directory dir, FieldInfos.FieldNumbers fieldNumbers, Lucene.Store.IOContext context, Executor intraMergeTaskExecutor, MergePolicy.OneMerge oneMerge)
    {
        if (context.DoContext() != IOContext.Context.MERGE)
        {
            throw new ArgumentException("IOContext.context should be MERGE; got: " + context.DoContext());
        }

        mergeStateCreationThread = ThreadWrapper.Create(Thread.CurrentThread);
        directory = dir;
        this.codec = segmentInfo.GetCodec();
        this.context = context;
        this.fieldInfosBuilder = new FieldInfos.Builder(fieldNumbers);
        this.mergeState = new MergeState(readers, segmentInfo, infoStream, intraMergeTaskExecutor, oneMerge);
        Lucene.Util.Version minVersion = Util.Version.LATEST;
        foreach (CodecReader reader in readers)
        {
            Lucene.Util.Version leafMinVersion = reader.GetMetaData().minVersion;
            if (leafMinVersion == null)
            {
                minVersion = null;
                break;
            }

            if (minVersion.OnOrAfter(leafMinVersion))
            {
                minVersion = leafMinVersion;
            }
        }

        if (Asserts.Enabled && !(segmentInfo.minVersion == null))
            throw new InvalidOperationException("The min version should be set by SegmentMerger for merged segments");
        segmentInfo.minVersion = minVersion;
        if (mergeState.infoStream.IsEnabled("SM"))
        {
            if (segmentInfo.GetIndexSort() != null)
            {
                mergeState.infoStream.Message("SM", "index sort during merge: " + segmentInfo.GetIndexSort());
            }
        }
    }

    /// <summary>
    /// True if any merging should happen
    /// </summary>
    internal bool ShouldMerge()
    {
        return mergeState.segmentInfo.MaxDoc() > 0;
    }

    private MergeState MergeState()
    {
        if (Asserts.Enabled && !(Thread.CurrentThread == mergeStateCreationThread))
            throw new InvalidOperationException("Thread.CurrentThread()==mergeStateCreationThread");
        return mergeState;
    }

    /// <summary>
    /// Merges the readers into the directory passed to the constructor
    /// </summary>
    /// <returns>The number of documents that were merged</returns>
    /// <exception cref = "CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    internal MergeState Merge()
    {
        if (!ShouldMerge())
        {
            throw new InvalidOperationException("Merge would result in 0 document segment");
        }

        MergeFieldInfos();
        int numMerged = MergeWithLogging(this.MergeFields, "stored fields");
        if (Asserts.Enabled && !(numMerged == mergeState.segmentInfo.MaxDoc()))
            throw new InvalidOperationException("numMerged=" + numMerged + " vs mergeState.segmentInfo.maxDoc()=" + mergeState.segmentInfo.MaxDoc());
        SegmentWriteState segmentWriteState = new SegmentWriteState(mergeState.infoStream, directory, mergeState.segmentInfo, mergeState.mergeFieldInfos, null, context);
        SegmentReadState segmentReadState = new SegmentReadState(directory, mergeState.segmentInfo, mergeState.mergeFieldInfos, IOContext.DEFAULT, segmentWriteState.segmentSuffix);
        if (mergeState.mergeFieldInfos.HasNorms())
        {
            MergeWithLogging(this.MergeNorms, segmentWriteState, segmentReadState, "norms", numMerged);
        }

        MergeWithLogging(this.MergeTerms, segmentWriteState, segmentReadState, "postings", numMerged);
        if (mergeState.mergeFieldInfos.HasDocValues())
        {
            MergeWithLogging(this.MergeDocValues, segmentWriteState, segmentReadState, "doc values", numMerged);
        }

        if (mergeState.mergeFieldInfos.HasPointValues())
        {
            MergeWithLogging(this.MergePoints, segmentWriteState, segmentReadState, "points", numMerged);
        }

        if (mergeState.mergeFieldInfos.HasVectorValues())
        {
            MergeWithLogging(this.MergeVectorValues, segmentWriteState, segmentReadState, "numeric vectors", numMerged);
        }

        if (mergeState.mergeFieldInfos.HasTermVectors())
        {
            MergeWithLogging(this.MergeTermVectors, "term vectors");
        }

        // write the merged infos
        MergeWithLogging(this.MergeFieldInfos, segmentWriteState, segmentReadState, "field infos", numMerged);
        return mergeState;
    }

    private void MergeFieldInfos(SegmentWriteState segmentWriteState, SegmentReadState segmentReadState)
    {
        codec.FieldInfosFormat().Write(directory, mergeState.segmentInfo, "", mergeState.mergeFieldInfos, context);
    }

    private void MergeDocValues(SegmentWriteState segmentWriteState, SegmentReadState segmentReadState)
    {
        MergeState mergeState = MergeState();
        DocValuesConsumer consumer = codec.DocValuesFormat().FieldsConsumer(segmentWriteState);
        try
        {
            consumer.Merge(mergeState);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, consumer);
            throw;
        }

        consumer.Dispose();
    }

    private void MergePoints(SegmentWriteState segmentWriteState, SegmentReadState segmentReadState)
    {
        MergeState mergeState = MergeState();
        PointsWriter writer = codec.PointsFormat().FieldsWriter(segmentWriteState);
        try
        {
            writer.Merge(mergeState);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, writer);
            throw;
        }

        writer.Dispose();
    }

    private void MergeNorms(SegmentWriteState segmentWriteState, SegmentReadState segmentReadState)
    {
        MergeState mergeState = MergeState();
        NormsConsumer consumer = codec.NormsFormat().NormsConsumer(segmentWriteState);
        try
        {
            consumer.Merge(mergeState);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, consumer);
            throw;
        }

        consumer.Dispose();
    }

    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    private void MergeTerms(SegmentWriteState segmentWriteState, SegmentReadState segmentReadState)
    {
        MergeState mergeState = MergeState();
        NormsProducer norms = mergeState.mergeFieldInfos.HasNorms() ? codec.NormsFormat().NormsProducer(segmentReadState) : null;
        try
        {
            NormsProducer normsMergeInstance = null;
            if (norms != null)
            {
                // Use the merge instance in order to reuse the same IndexInput for all terms
                normsMergeInstance = norms.GetMergeInstance();
            }

            if (mergeState.mergeFieldInfos.HasPostings())
            {
                FieldsConsumer consumer = codec.PostingsFormat().FieldsConsumer(segmentWriteState);
                try
                {
                    consumer.Merge(mergeState, normsMergeInstance);
                }
                catch (Exception t)
                {
                    IOUtils.CloseWhileSuppressingExceptions(t, consumer);
                    throw;
                }

                consumer.Dispose();
            }
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, norms);
            throw;
        }

        norms?.Dispose();
    }

    private void MergeFieldInfos()
    {
        foreach (FieldInfos readerFieldInfos in mergeState.fieldInfos)
        {
            foreach (FieldInfo fi in readerFieldInfos)
            {
                fieldInfosBuilder.Add(fi);
            }
        }

        mergeState.mergeFieldInfos = fieldInfosBuilder.Finish();
    }

    /// <summary>
    /// Merge stored fields from each of the segments into the new one.
    /// </summary>
    /// <returns>The number of documents in all of the readers</returns>
    /// <exception cref = "CorruptIndexException">if the index is corrupt</exception>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    private int MergeFields()
    {
        MergeState mergeState = MergeState();
        StoredFieldsWriter fieldsWriter = codec.StoredFieldsFormat().FieldsWriter(directory, mergeState.segmentInfo, context);
        int result;
        try
        {
            result = fieldsWriter.Merge(mergeState);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, fieldsWriter);
            throw;
        }

        fieldsWriter.Dispose();
        return result;
    }

    /// <summary>
    /// Merge the TermVectors from each of the segments into the new one.
    /// </summary>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    private int MergeTermVectors()
    {
        MergeState mergeState = MergeState();
        TermVectorsWriter termVectorsWriter = codec.TermVectorsFormat().VectorsWriter(directory, mergeState.segmentInfo, context);
        int numMerged;
        try
        {
            numMerged = termVectorsWriter.Merge(mergeState);
            if (Asserts.Enabled && !(numMerged == mergeState.segmentInfo.MaxDoc()))
                throw new InvalidOperationException("numMerged==mergeState.segmentInfo.MaxDoc()");
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, termVectorsWriter);
            throw;
        }

        termVectorsWriter.Dispose();
        return numMerged;
    }

    private void MergeVectorValues(SegmentWriteState segmentWriteState, SegmentReadState segmentReadState)
    {
        MergeState mergeState = MergeState();
        KnnVectorsWriter writer = codec.KnnVectorsFormat().FieldsWriter(segmentWriteState);
        try
        {
            writer.Merge(mergeState);
        }
        catch (Exception t)
        {
            IOUtils.CloseWhileSuppressingExceptions(t, writer);
            throw;
        }

        writer.Dispose();
    }

    private delegate int Merger();

    private delegate void VoidMerger(SegmentWriteState segmentWriteState, SegmentReadState segmentReadState);

    private int MergeWithLogging(Merger merger, string formatName)
    {
        long t0 = 0;
        if (mergeState.infoStream.IsEnabled("SM"))
        {
            t0 = DummySystem.NanoTime();
        }

        int numMerged = merger();
        if (mergeState.infoStream.IsEnabled("SM"))
        {
            mergeState.infoStream.Message("SM", TimeUnit.NANOSECONDS.ToMillis(DummySystem.NanoTime() - t0) + " ms to merge " + formatName + " [" + numMerged + " docs]");
        }

        return numMerged;
    }

    private void MergeWithLogging(VoidMerger merger, SegmentWriteState segmentWriteState, SegmentReadState segmentReadState, string formatName, int numMerged)
    {
        long t0 = 0;
        if (mergeState.infoStream.IsEnabled("SM"))
        {
            t0 = DummySystem.NanoTime();
        }

        merger(segmentWriteState, segmentReadState);
        long t1 = DummySystem.NanoTime();
        if (mergeState.infoStream.IsEnabled("SM"))
        {
            mergeState.infoStream.Message("SM", TimeUnit.NANOSECONDS.ToMillis(t1 - t0) + " ms to merge " + formatName + " [" + numMerged + " docs]");
        }
    }

    internal void CleanupMerge()
    {
        CleanupMerge(new HashSet<KnnVectorsReader>(ReferenceEqualityComparer.Instance));
    }

    /// <summary>
    /// Finishes each merge instance exactly once, skipping any the caller has already finished.
    ///
    /// <p>A partitioned merge builds one merger per output over the same input readers, and {@link
    /// KnnVectorsReader#getMergeInstance()} may return {@code this} -- {@code
    /// Lucene99FlatVectorsReader} does, having only flipped the read advice on an input it keeps.
    /// Finishing once per output would then touch that input again after the first call reverted it,
    /// so the outputs share the set of readers they have finished.
    /// </summary>
    internal void CleanupMerge(HashSet<KnnVectorsReader> finished)
    {
        foreach (KnnVectorsReader reader in mergeState.knnVectorsReaders)
        {
            // Keyed on the reader underneath: every output of a partitioned merge narrows the same one.
            if (reader != null && finished.Add(DocRangeKnnVectorsReader.Unwrap(reader)))
            {
                reader.FinishMerge();
            }
        }

        foreach (StoredFieldsReader reader in mergeState.storedFieldsReaders)
        {
            if (reader != null)
            {
                reader.FinishMerge();
            }
        }
    }
}