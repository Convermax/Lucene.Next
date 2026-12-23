using Lucene.Codecs;
using Lucene.Document.Column;
using static Lucene.Index.DocumentsWriterDeleteQueue;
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
using System.Collections;
using System.Runtime.CompilerServices;

namespace Lucene.Index;
public sealed class DocumentsWriterPerThread : Accountable, IDummyLockLike
{
    private Exception abortingException;
    private void OnAbortingException(Exception throwable)
    {
        if (Asserts.Enabled && !(throwable != null))
            throw new InvalidOperationException("aborting exception must not be null");
        if (Asserts.Enabled && !(abortingException == null))
            throw new InvalidOperationException("aborting exception has already been set");
        abortingException = throwable;
    }

    internal bool IsAborted()
    {
        return aborted;
    }

    internal sealed class FlushedSegment
    {
        internal readonly SegmentCommitInfo segmentInfo;
        internal readonly FieldInfos fieldInfos;
        internal readonly FrozenBufferedUpdates segmentUpdates;
        internal readonly FixedBitSet liveDocs;
        internal readonly Lucene.Index.Sorter.DocMap sortMap;
        internal readonly int delCount;
        internal FlushedSegment(InfoStream infoStream, SegmentCommitInfo segmentInfo, FieldInfos fieldInfos, BufferedUpdates segmentUpdates, FixedBitSet liveDocs, int delCount, Lucene.Index.Sorter.DocMap sortMap)
        {
            this.segmentInfo = segmentInfo;
            this.fieldInfos = fieldInfos;
            this.segmentUpdates = segmentUpdates != null && segmentUpdates.Any() ? new FrozenBufferedUpdates(infoStream, segmentUpdates, segmentInfo) : null;
            this.liveDocs = liveDocs;
            this.delCount = delCount;
            this.sortMap = sortMap;
        }
    }

    /// <summary>
    /// Called if we hit an exception at a bad time (when updating the index files) and must discard
    /// all currently buffered docs. This resets our state, discarding any docs added since last flush.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining | MethodImplOptions.NoOptimization)]
    internal void Abort()
    {
        aborted = true;
        pendingNumDocs.AddAndGet(-numDocsInRAM);
        try
        {
            if (infoStream.IsEnabled("DWPT"))
            {
                infoStream.Message("DWPT", "now abort");
            }

            try
            {
                indexingChain.Abort();
            }
            finally
            {
                pendingUpdates.Clear();
            }
        }
        finally
        {
            if (infoStream.IsEnabled("DWPT"))
            {
                infoStream.Message("DWPT", "done abort");
            }
        }
    }

    private static readonly bool INFO_VERBOSE = false;
    internal readonly Codec codec;
    internal readonly TrackingDirectoryWrapper directory;
    private readonly IndexingChain indexingChain;
    // Updates for our still-in-RAM (to be flushed next) segment
    private readonly BufferedUpdates pendingUpdates;
    // Current segment we are working on
    private readonly Lucene.Index.SegmentInfo segmentInfo;
    // True if we aborted
    private bool aborted = false;
    private SetOnce<bool> flushPending = new SetOnce<bool>();
    private /*volatile*/ long lastCommittedBytesUsed;
    private SetOnce<bool> hasFlushed = new SetOnce<bool>();
    private readonly FieldInfos.Builder fieldInfos;
    private readonly InfoStream infoStream;
    private int numDocsInRAM;
    internal readonly DocumentsWriterDeleteQueue deleteQueue;
    private readonly Lucene.Index.DocumentsWriterDeleteQueue.DeleteSlice deleteSlice;
    private readonly NumberFormat nf = NumberFormat.GetInstance(Locale.ROOT);
    private readonly AtomicInt64 pendingNumDocs;
    private readonly LiveIndexWriterConfig indexWriterConfig;
    private readonly bool enableTestPoints;
    private readonly System.Threading.Lock @lock = new System.Threading.Lock();
    private int[] deleteDocIDs = new int[0];
    private int numDeletedDocIds = 0;
    private readonly int indexMajorVersionCreated;
    private readonly bool hasParentField;
    internal DocumentsWriterPerThread(int indexMajorVersionCreated, string segmentName, Lucene.Store.Directory directoryOrig, Lucene.Store.Directory directory, LiveIndexWriterConfig indexWriterConfig, DocumentsWriterDeleteQueue deleteQueue, FieldInfos.Builder fieldInfos, AtomicInt64 pendingNumDocs, bool enableTestPoints)
    {
        this.indexMajorVersionCreated = indexMajorVersionCreated;
        this.directory = new TrackingDirectoryWrapper(directory);
        this.fieldInfos = fieldInfos;
        this.indexWriterConfig = indexWriterConfig;
        this.infoStream = indexWriterConfig.GetInfoStream();
        this.codec = indexWriterConfig.GetCodec();
        this.pendingNumDocs = pendingNumDocs;
        pendingUpdates = new BufferedUpdates(segmentName);
        this.deleteQueue = Objects.RequireNonNull(deleteQueue);
        if (Asserts.Enabled && !(numDocsInRAM == 0))
            throw new InvalidOperationException("num docs " + numDocsInRAM);
        deleteSlice = deleteQueue.NewSlice();
        segmentInfo = new Lucene.Index.SegmentInfo(directoryOrig, Util.Version.LATEST, Util.Version.LATEST, segmentName, -1, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), indexWriterConfig.GetIndexSort());
        if (Asserts.Enabled && !(numDocsInRAM == 0))
            throw new InvalidOperationException("numDocsInRAM==0");
        if (INFO_VERBOSE && infoStream.IsEnabled("DWPT"))
        {
            infoStream.Message("DWPT", Thread.CurrentThread.GetName() + " init seg=" + segmentName + " delQueue=" + deleteQueue);
        }

        this.enableTestPoints = enableTestPoints;
        indexingChain = new IndexingChain(indexMajorVersionCreated, segmentInfo, this.directory, fieldInfos, indexWriterConfig, this.OnAbortingException);
        this.hasParentField = indexWriterConfig.GetParentField() != null;
    }

    internal void TestPoint(string message)
    {
        if (enableTestPoints)
        {
            // don't enable unless you need them.
            if (Asserts.Enabled && !(infoStream.IsEnabled("TP")))
                throw new InvalidOperationException("infoStream.IsEnabled(\"TP\")");
            infoStream.Message("TP", message);
        }
    }

    /// <summary>
    /// Anything that will add N docs to the index should reserve first to make sure it's allowed.
    /// </summary>
    private void ReserveOneDoc()
    {
        if (pendingNumDocs.IncrementAndGet() > IndexWriter.GetActualMaxDocs())
        {
            // Reserve failed: put the one doc back and throw exc:
            pendingNumDocs.DecrementAndGet();
            throw new ArgumentException("number of documents in the index cannot exceed " + IndexWriter.GetActualMaxDocs());
        }
    }

    /// <summary>
    /// Atomically reserves capacity for {@code n} docs.
    /// </summary>
    /// <exception cref = "IllegalArgumentException">if reserving {@code n} docs would exceed the maximum number of
    ///     documents allowed in the index</exception>
    private void ReserveDocs(int n)
    {
        if (Asserts.Enabled && !(n >= 0))
            throw new InvalidOperationException("n>=0");
        if (n == 0)
        {
            return;
        }

        int maxDocs = IndexWriter.GetActualMaxDocs();
        while (true)
        {
            long current = pendingNumDocs.Get();
            long next = current + n;
            if (next > maxDocs)
            {
                throw new ArgumentException("number of documents in the index cannot exceed " + maxDocs);
            }

            if (pendingNumDocs.CompareAndSet(current, next))
            {
                return;
            }
        }
    }

    internal long UpdateDocuments(IEnumerable<IEnumerable<IndexableField>> docs, DocumentsWriterDeleteQueue.INode deleteNode, DocumentsWriter.FlushNotifications flushNotifications, Runnable onNewDocOnRAM)
    {
        try
        {
            TestPoint("DocumentsWriterPerThread addDocuments start");
            if (Asserts.Enabled && !(abortingException == null))
                throw new InvalidOperationException("DWPT has hit aborting exception but is still indexing");
            if (INFO_VERBOSE && infoStream.IsEnabled("DWPT"))
            {
                infoStream.Message("DWPT", Thread.CurrentThread.GetName() + " update delTerm=" + deleteNode + " docID=" + numDocsInRAM + " seg=" + segmentInfo.name);
            }

            int docsInRamBefore = numDocsInRAM;
            bool allDocsIndexed = false;
            try
            {
                IPeekableEnumerator<IEnumerable<IndexableField>> iterator = docs.GetEnumerator().AsPeekable();
                while (iterator.HasNext())
                {
                    IEnumerable<IndexableField> doc = iterator.Next();
                    bool isLastDoc = iterator.HasNext() == false;
                    if (hasParentField == false && segmentInfo.GetIndexSort() != null && isLastDoc == false && indexMajorVersionCreated >= Lucene.Util.Version.LUCENE_10_0_0.major)
                    {
                        // sort is configured but parent field is missing, yet we have a doc-block
                        // yet we must not fail if this index was created in an earlier version where this
                        // behavior was permitted.
                        throw new ArgumentException("a parent field must be set in order to use document blocks with index sorting; see IndexWriterConfig#setParentField");
                    }

                    // Even on exception, the document is still added (but marked
                    // deleted), so we don't need to un-reserve at that point.
                    // Aborting exceptions will actually "lose" more than one
                    // document, so the counter will be "wrong" in that case, but
                    // it's very hard to fix (we can't easily distinguish aborting
                    // vs non-aborting exceptions):
                    ReserveOneDoc();
                    try
                    {
                        indexingChain.ProcessDocument(numDocsInRAM++, doc, isLastDoc);
                    }
                    finally
                    {
                        onNewDocOnRAM();
                    }
                }

                int numDocs = numDocsInRAM - docsInRamBefore;
                if (numDocs > 1)
                {
                    segmentInfo.SetHasBlocks();
                }

                allDocsIndexed = true;
                return FinishDocuments(deleteNode, docsInRamBefore);
            }
            finally
            {
                if (!allDocsIndexed && !aborted)
                {
                    // the iterator threw an exception that is not aborting
                    // go and mark all docs from this block as deleted
                    DeleteLastDocs(numDocsInRAM - docsInRamBefore);
                }
            }
        }
        finally
        {
            MaybeAbort("updateDocuments", flushNotifications);
        }
    }

    internal long UpdateBatch(ColumnBatch columnBatch, DocumentsWriterDeleteQueue.INode deleteNode, DocumentsWriter.FlushNotifications flushNotifications, Action<int> onNewDocsOnRAM)
    {
        try
        {
            TestPoint("DocumentsWriterPerThread addBatch start");
            if (Asserts.Enabled && !(abortingException == null))
                throw new InvalidOperationException("DWPT has hit aborting exception but is still indexing");
            if (INFO_VERBOSE && infoStream.IsEnabled("DWPT"))
            {
                infoStream.Message("DWPT", Thread.CurrentThread.GetName() + " update batch" + " docID=" + numDocsInRAM + " seg=" + segmentInfo.name);
            }

            int docsInRamBefore = numDocsInRAM;
            int numDocs = columnBatch.NumDocs();
            bool allDocsIndexed = false;
            // Atomically reserve all doc IDs up front. On failure reserveDocs fully rolls back, so
            // pendingNumDocs is never left holding orphaned reservations. Done before the try/finally
            // because nothing has been accounted for yet — if this throws, there is no cleanup to do.
            ReserveDocs(numDocs);
            numDocsInRAM += numDocs;
            onNewDocsOnRAM.Accept(numDocs);
            try
            {
                indexingChain.ProcessBatch(docsInRamBefore, columnBatch);
                // A batch is N independent documents, not a parent-child block, so we deliberately
                // do not call segmentInfo.setHasBlocks() here.
                allDocsIndexed = true;
                return FinishDocuments(deleteNode, docsInRamBefore);
            }
            finally
            {
                if (!allDocsIndexed && !aborted)
                {
                    // the iterator threw an exception that is not aborting
                    // go and mark all docs from this block as deleted
                    DeleteLastDocs(numDocsInRAM - docsInRamBefore);
                }
            }
        }
        finally
        {
            MaybeAbort("updateBatch", flushNotifications);
        }
    }

    private long FinishDocuments(DocumentsWriterDeleteQueue.INode deleteNode, int docIdUpTo)
    {
        /*
         * here we actually finish the document in two steps 1. push the delete into
         * the queue and update our slice. 2. increment the DWPT private document
         * id.
         *
         * the updated slice we get from 1. holds all the deletes that have occurred
         * since we updated the slice the last time.
         */
        // Apply delTerm only after all indexing has
        // succeeded, but apply it only to docs prior to when
        // this batch started:
        long seqNo;
        if (deleteNode != null)
        {
            seqNo = deleteQueue.Add(deleteNode, deleteSlice);
            if (Asserts.Enabled && !(deleteSlice.IsTail(deleteNode)))
                throw new InvalidOperationException("expected the delete term as the tail item");
            deleteSlice.Apply(pendingUpdates, docIdUpTo);
            return seqNo;
        }
        else
        {
            seqNo = deleteQueue.UpdateSlice(deleteSlice);
            if (seqNo < 0)
            {
                seqNo = -seqNo;
                deleteSlice.Apply(pendingUpdates, docIdUpTo);
            }
            else
            {
                deleteSlice.Reset();
            }
        }

        return seqNo;
    }

    // This method marks the last N docs as deleted. This is used
    // in the case of a non-aborting exception. There are several cases
    // where we fail a document ie. due to an exception during analysis
    // that causes the doc to be rejected but won't cause the DWPT to be
    // stale nor the entire IW to abort and shutdown. In such a case
    // we only mark these docs as deleted and turn it into a livedocs
    // during flush
    private void DeleteLastDocs(int docCount)
    {
        int from = numDocsInRAM - docCount;
        int to = numDocsInRAM;
        deleteDocIDs = ArrayUtil.Grow(deleteDocIDs, numDeletedDocIds + (to - from));
        for (int docId = from; docId < to; docId++)
        {
            deleteDocIDs[numDeletedDocIds++] = docId;
        } // NOTE: we do not trigger flush here.  This is
    // potentially a RAM leak, if you have an app that tries
    // to add docs but every single doc always hits a
    // non-aborting exception.  Allowing a flush here gets
    // very messy because we are only invoked when handling
    // exceptions so to do this properly, while handling an
    // exception we'd have to go off and flush new deletes
    // which is risky (likely would hit some other
    // confounding exception).
    }

    /// <summary>
    /// Returns the number of RAM resident documents in this {@link DocumentsWriterPerThread}
    /// </summary>
    public int GetNumDocsInRAM()
    {
        // public for FlushPolicy
        return numDocsInRAM;
    }

    /// <summary>
    /// Prepares this DWPT for flushing. This method will freeze and return the {@link
    /// DocumentsWriterDeleteQueue}s global buffer and apply all pending deletes to this DWPT.
    /// </summary>
    internal FrozenBufferedUpdates PrepareFlush()
    {
        if (Asserts.Enabled && !(numDocsInRAM > 0))
            throw new InvalidOperationException("numDocsInRAM>0");
        FrozenBufferedUpdates globalUpdates = deleteQueue.FreezeGlobalBuffer(deleteSlice);
        /* deleteSlice can possibly be null if we have hit non-aborting exceptions during indexing and never succeeded
         adding a document. */
        if (deleteSlice != null)
        {
            // apply all deletes before we flush and release the delete slice
            deleteSlice.Apply(pendingUpdates, numDocsInRAM);
            if (Asserts.Enabled && !(deleteSlice.IsEmpty()))
                throw new InvalidOperationException("deleteSlice.IsEmpty()");
            deleteSlice.Reset();
        }

        return globalUpdates;
    }

    /// <summary>
    /// Flush all pending docs to a new segment
    /// </summary>
    internal Lucene.Index.DocumentsWriterPerThread.FlushedSegment Flush(DocumentsWriter.FlushNotifications flushNotifications)
    {
        if (Asserts.Enabled && !(flushPending.TryGet(out bool? dummy) == true))
            throw new InvalidOperationException("flushPending.Get()==true");
        if (Asserts.Enabled && !(numDocsInRAM > 0))
            throw new InvalidOperationException("numDocsInRAM>0");
        if (Asserts.Enabled && !(deleteSlice.IsEmpty()))
            throw new InvalidOperationException("all deletes must be applied in prepareFlush");
        segmentInfo.SetMaxDoc(numDocsInRAM);
        SegmentWriteState flushState = new SegmentWriteState(infoStream, directory, segmentInfo, fieldInfos.Finish(), pendingUpdates, IOContext.Flush(new FlushInfo(numDocsInRAM, lastCommittedBytesUsed)));
        double startMBUsed = Interlocked.Read(ref lastCommittedBytesUsed) / 1024.0 / 1024.0;
        // Apply delete-by-docID now (delete-byDocID only
        // happens when an exception is hit processing that
        // doc, eg if analyzer has some problem w/ the text):
        if (numDeletedDocIds > 0)
        {
            flushState.liveDocs = new FixedBitSet(numDocsInRAM);
            flushState.liveDocs.Set(0, numDocsInRAM);
            for (int i = 0; i < numDeletedDocIds; i++)
            {
                flushState.liveDocs.Clear(deleteDocIDs[i]);
            }

            flushState.delCountOnFlush = numDeletedDocIds;
            deleteDocIDs = new int[0];
        }

        if (aborted)
        {
            if (infoStream.IsEnabled("DWPT"))
            {
                infoStream.Message("DWPT", "flush: skip because aborting is set");
            }

            return null;
        }

        long t0 = DummySystem.NanoTime();
        if (infoStream.IsEnabled("DWPT"))
        {
            infoStream.Message("DWPT", "flush postings as segment " + flushState.segmentInfo.name + " numDocs=" + numDocsInRAM);
        }

        Sorter.PackableDocMap packableSortMap;
        try
        {
            DocIdSetIterator softDeletedDocs;
            if (indexWriterConfig.GetSoftDeletesField() != null)
            {
                softDeletedDocs = indexingChain.GetHasDocValues(indexWriterConfig.GetSoftDeletesField());
            }
            else
            {
                softDeletedDocs = null;
            }

            packableSortMap = indexingChain.Flush(flushState);
            if (softDeletedDocs == null)
            {
                flushState.softDelCountOnFlush = 0;
            }
            else
            {
                flushState.softDelCountOnFlush = PendingSoftDeletes.CountSoftDeletes(softDeletedDocs, flushState.liveDocs);
                if (Asserts.Enabled && !(flushState.segmentInfo.MaxDoc() >= flushState.softDelCountOnFlush + flushState.delCountOnFlush))
                    throw new InvalidOperationException("flushState.segmentInfo.MaxDoc()>=flushState.softDelCountOnFlush+flushState.delCountOnFlush");
            }

            // We clear this here because we already resolved them (private to this segment) when writing
            // postings:
            pendingUpdates.ClearDeleteTerms();
            segmentInfo.SetFiles(new HashSet<string>(directory.GetCreatedFiles()));
            SegmentCommitInfo segmentInfoPerCommit = new SegmentCommitInfo(segmentInfo, 0, flushState.softDelCountOnFlush, -1L, -1L, -1L, StringHelper.RandomId());
            if (infoStream.IsEnabled("DWPT"))
            {
                infoStream.Message("DWPT", "new segment has " + (flushState.liveDocs == null ? 0 : flushState.delCountOnFlush) + " deleted docs");
                infoStream.Message("DWPT", "new segment has " + flushState.softDelCountOnFlush + " soft-deleted docs");
                infoStream.Message("DWPT", "new segment has " + (flushState.fieldInfos.HasTermVectors() ? "vectors" : "no vectors") + "; " + (flushState.fieldInfos.HasNorms() ? "norms" : "no norms") + "; " + (flushState.fieldInfos.HasDocValues() ? "docValues" : "no docValues") + "; " + (flushState.fieldInfos.HasProx() ? "prox" : "no prox") + "; " + (flushState.fieldInfos.HasFreq() ? "freqs" : "no freqs"));
                infoStream.Message("DWPT", "flushedFiles=" + segmentInfoPerCommit.Files());
                infoStream.Message("DWPT", "flushed codec=" + codec);
            }

            BufferedUpdates segmentDeletes;
            if (pendingUpdates.deleteQueries.IsEmpty() && pendingUpdates.numFieldUpdates.Get() == 0)
            {
                pendingUpdates.Clear();
                segmentDeletes = null;
            }
            else
            {
                segmentDeletes = pendingUpdates;
            }

            if (infoStream.IsEnabled("DWPT"))
            {
                double newSegmentSize = segmentInfoPerCommit.SizeInBytes() / 1024.0 / 1024.0;
                infoStream.Message("DWPT", "flushed: segment=" + segmentInfo.name + " ramUsed=" + nf.Format(startMBUsed) + " MB" + " newFlushedSize=" + nf.Format(newSegmentSize) + " MB" + " docs/MB=" + nf.Format(flushState.segmentInfo.MaxDoc() / newSegmentSize));
            }

            if (Asserts.Enabled && !(segmentInfo != null))
                throw new InvalidOperationException("segmentInfo!=null");
            Lucene.Index.DocumentsWriterPerThread.FlushedSegment fs = new Lucene.Index.DocumentsWriterPerThread.FlushedSegment(infoStream, segmentInfoPerCommit, flushState.fieldInfos, segmentDeletes, flushState.liveDocs, flushState.delCountOnFlush, packableSortMap != null ? packableSortMap.Pack() : null); // Use a packed version as the lifetime of FlushedSegment is long.
            SealFlushedSegment(fs, packableSortMap, flushNotifications);
            if (infoStream.IsEnabled("DWPT"))
            {
                infoStream.Message("DWPT", "flush time " + ((DummySystem.NanoTime() - t0) / (double)(TimeUnit.MILLISECONDS.ToNanos(1))) + " ms");
            }

            return fs;
        }
        catch (Exception t)
        {
            OnAbortingException(t);
            throw;
        }
        finally
        {
            MaybeAbort("flush", flushNotifications);
            hasFlushed.Set(true);
        }
    }

    private void MaybeAbort(string location, DocumentsWriter.FlushNotifications flushNotifications)
    {
        if (abortingException != null && aborted == false)
        {
            // if we are already aborted don't do anything here
            try
            {
                Abort();
            }
            finally
            {
                // whatever we do here we have to fire this tragic event up.
                flushNotifications.OnTragicEvent(abortingException, location);
            }
        }
    }

    private readonly HashSet<string> filesToDelete = new HashSet<string>();
    internal HashSet<string> PendingFilesToDelete()
    {
        return filesToDelete;
    }

    private FixedBitSet SortLiveDocs(Bits liveDocs, Lucene.Index.Sorter.DocMap sortMap)
    {
        if (Asserts.Enabled && !(liveDocs != null && sortMap != null))
            throw new InvalidOperationException("liveDocs!=null&&sortMap!=null");
        FixedBitSet sortedLiveDocs = new FixedBitSet(liveDocs.Length());
        sortedLiveDocs.Set(0, liveDocs.Length());
        for (int i = 0; i < liveDocs.Length(); i++)
        {
            if (liveDocs[i] == false)
            {
                sortedLiveDocs.Clear(sortMap.OldToNew(i));
            }
        }

        return sortedLiveDocs;
    }

    /// <summary>
    /// Seals the {@link SegmentInfo} for the new flushed segment and persists the deleted documents
    /// {@link FixedBitSet}.
    /// </summary>
    internal void SealFlushedSegment(Lucene.Index.DocumentsWriterPerThread.FlushedSegment flushedSegment, Lucene.Index.Sorter.DocMap sortMap, DocumentsWriter.FlushNotifications flushNotifications)
    {
        if (Asserts.Enabled && !(flushedSegment != null))
            throw new InvalidOperationException("flushedSegment!=null");
        SegmentCommitInfo newSegment = flushedSegment.segmentInfo;
        IndexWriter.SetDiagnostics(newSegment.info, IndexWriter.SOURCE_FLUSH);
        Lucene.Store.IOContext context = IOContext.Flush(new FlushInfo(newSegment.info.MaxDoc(), newSegment.SizeInBytes()));
        try
        {
            if (indexWriterConfig.GetUseCompoundFile())
            {
                ISet<string> originalFiles = newSegment.info.Files();
                // TODO: like addIndexes, we are relying on createCompoundFile to successfully cleanup...
                IndexWriter.CreateCompoundFile(infoStream, new TrackingDirectoryWrapper(directory), newSegment.info, context, flushNotifications.DeleteUnusedFiles);
                filesToDelete.AddAll(originalFiles);
                newSegment.info.SetUseCompoundFile(true);
            }

            // Have codec write SegmentInfo.  Must do this after
            // creating CFS so that 1) .si isn't slurped into CFS,
            // and 2) .si reflects useCompoundFile=true change
            // above:
            codec.SegmentInfoFormat().Write(directory, newSegment.info, context);
            // TODO: ideally we would freeze newSegment here!!
            // because any changes after writing the .si will be
            // lost...
            // Must write deleted docs after the CFS so we don't
            // slurp the del file into CFS:
            if (flushedSegment.liveDocs != null)
            {
                int delCount = flushedSegment.delCount;
                if (Asserts.Enabled && !(delCount > 0))
                    throw new InvalidOperationException("delCount>0");
                if (infoStream.IsEnabled("DWPT"))
                {
                    infoStream.Message("DWPT", "flush: write " + delCount + " deletes gen=" + flushedSegment.segmentInfo.GetDelGen());
                }

                SegmentCommitInfo info = flushedSegment.segmentInfo;
                Codec codec = info.info.GetCodec();
                FixedBitSet bits;
                if (sortMap == null)
                {
                    bits = flushedSegment.liveDocs;
                }
                else
                {
                    bits = SortLiveDocs(flushedSegment.liveDocs, sortMap);
                }

                codec.LiveDocsFormat().WriteLiveDocs(bits, directory, info, delCount, context);
                newSegment.SetDelCount(delCount);
                newSegment.AdvanceDelGen();
            }
        }
        catch (Exception t)
        {
            if (infoStream.IsEnabled("DWPT"))
            {
                infoStream.Message("DWPT", "hit exception creating compound file for newly flushed segment " + newSegment.info.name);
            }

            throw;
        }
    }

    /// <summary>
    /// Get current segment info we are writing.
    /// </summary>
    internal Lucene.Index.SegmentInfo GetSegmentInfo()
    {
        return segmentInfo;
    }

    public long RamBytesUsed()
    {
        if (Asserts.Enabled && !(@lock.IsHeldByCurrentThread()))
            throw new InvalidOperationException("@lock.IsHeldByCurrentThread()");
        return (deleteDocIDs.Length * (long)(sizeof(int))) + pendingUpdates.RamBytesUsed() + indexingChain.RamBytesUsed();
    }

    public ICollection<Accountable> GetChildResources()
    {
        if (Asserts.Enabled && !(@lock.IsHeldByCurrentThread()))
            throw new InvalidOperationException("@lock.IsHeldByCurrentThread()");
        return ListUtils.Of<Accountable>(pendingUpdates, indexingChain);
    }

    public override string ToString()
    {
        return "DocumentsWriterPerThread [pendingDeletes=" + pendingUpdates + ", segment=" + segmentInfo.name + ", aborted=" + JavaText.Format(aborted) + ", numDocsInRAM=" + numDocsInRAM + ", deleteQueue=" + deleteQueue + ", " + numDeletedDocIds + " deleted docIds" + "]";
    }

    /// <summary>
    /// Returns true iff this DWPT is marked as flush pending
    /// </summary>
    internal bool IsFlushPending()
    {
        return flushPending.TryGet(out bool? dummy) == true;
    }

    internal bool IsQueueAdvanced()
    {
        return deleteQueue.IsAdvanced();
    }

    /// <summary>
    /// Sets this DWPT as flush pending. This can only be set once.
    /// </summary>
    internal void SetFlushPending()
    {
        flushPending.Set(true);
    }

    /// <summary>
    /// Returns the last committed bytes for this DWPT. This method can be called without acquiring the
    /// DWPTs lock.
    /// </summary>
    internal long GetLastCommittedBytesUsed()
    {
        return Interlocked.Read(ref lastCommittedBytesUsed);
    }

    /// <summary>
    /// Commits the current {@link #ramBytesUsed()} and stores its value for later reuse. The last
    /// committed bytes used can be retrieved via {@link #getLastCommittedBytesUsed()}
    /// </summary>
    internal void CommitLastBytesUsed(long delta)
    {
        if (Asserts.Enabled && !(IsHeldByCurrentThread()))
            throw new InvalidOperationException("IsHeldByCurrentThread()");
        if (Asserts.Enabled && !(GetCommitLastBytesUsedDelta() == delta))
            throw new InvalidOperationException("delta has changed");
        Interlocked.Add(ref lastCommittedBytesUsed, delta);
    }

    /// <summary>
    /// Calculates the delta between the last committed bytes used and the currently used ram.
    /// </summary>
    /// <returns>the delta between the current {@link #ramBytesUsed()} and the current {@link
    ///     #getLastCommittedBytesUsed()}</returns>
    /// <remarks>@see#commitLastBytesUsed(long)</remarks>
    internal long GetCommitLastBytesUsedDelta()
    {
        if (Asserts.Enabled && !(IsHeldByCurrentThread()))
            throw new InvalidOperationException("IsHeldByCurrentThread()");
        long delta = RamBytesUsed() - Interlocked.Read(ref lastCommittedBytesUsed);
        return delta;
    }

    public void Lock()
    {
        @lock.Lock();
    }

    public void LockInterruptibly()
    {
        @lock.LockInterruptibly();
    }

    public bool TryLock()
    {
        return @lock.TryLock();
    }

    public bool TryLock(long time, TimeUnit unit)
    {
        return @lock.TryLock(time, unit);
    }

    /// <summary>
    /// Returns true if the DWPT's lock is held by the current thread
    /// </summary>
    /// <remarks>@seeReentrantLock#isHeldByCurrentThread()</remarks>
    internal bool IsHeldByCurrentThread()
    {
        return @lock.IsHeldByCurrentThread();
    }

    public void Unlock()
    {
        @lock.Unlock();
    }

    public Condition NewCondition()
    {
        throw new NotSupportedException();
    }

    /// <summary>
    /// Returns <code>true</code> iff this DWPT has been flushed
    /// </summary>
    internal bool HasFlushed()
    {
        return hasFlushed.TryGet(out bool? dummy) == true;
    }
}