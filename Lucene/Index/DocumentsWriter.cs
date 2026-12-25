using Lucene.Documents.Columns;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// This class accepts multiple added documents and directly writes segment files.
/// </para>
/// <para>
/// Each added document is passed to the indexing chain, which in turn processes the document into
/// the different codec formats. Some formats write bytes to files immediately, e.g. stored fields
/// and term vectors, while others are buffered by the indexing chain and written only on flush.
/// </para>
/// <para>
/// Once we have used our allowed RAM buffer, or the number of added docs is large enough (in the
/// case we are flushing by doc count instead of RAM usage), we create a real segment and flush it to
/// the Directory.
/// </para>
/// <para>
/// Threads:
/// </para>
/// <para>
/// Multiple threads are allowed into addDocument at once. There is an initial synchronized call
/// to <see cref="DocumentsWriterFlushControl.ObtainAndLock()"/> which allocates a DWPT for this indexing
/// thread. The same thread will not necessarily get the same DWPT over time. Then updateDocuments is
/// called on that DWPT without synchronization (most of the "heavy lifting" is in this call). Once a
/// DWPT fills up enough RAM or hold enough documents in memory the DWPT is checked out for flush and
/// all changes are written to the directory. Each DWPT corresponds to one segment being written.
/// </para>
/// <para>
/// When flush is called by IndexWriter we check out all DWPTs that are associated with the
/// current <see cref="DocumentsWriterDeleteQueue"/> out of the <see cref="DocumentsWriterPerThreadPool"/> and
/// write them to disk. The flush process can piggyback on incoming indexing threads or even block
/// them from adding documents if flushing can't keep up with new documents being added. Unless the
/// stall control kicks in to block indexing threads flushes are happening concurrently to actual
/// index requests.
/// </para>
/// <para>
/// Exceptions:
/// </para>
/// <para>
/// Because this class directly updates in-memory posting lists, and flushes stored fields and
/// term vectors directly to files in the directory, there are certain limited times when an
/// exception can corrupt this state. For example, a disk full while flushing stored fields leaves
/// this file in a corrupt state. Or, an OOM exception while appending to the in-memory posting lists
/// can corrupt that posting list. We call such exceptions "aborting exceptions". In these cases we
/// must call abort() to discard all docs added since the last flush.
/// </para>
/// <para>
/// All other exceptions ("non-aborting exceptions") can still partially update the index
/// structures. These updates are consistent, but, they represent only a part of the document seen up
/// until the exception was hit. When this happens, we immediately mark the document as deleted so
/// that the document is always atomically ("all or none") added to the index.
/// </para>
/// </summary>
internal sealed class DocumentsWriter : IDisposable, IAccountable
{
    private readonly AtomicInt64 pendingNumDocs;
    private readonly IFlushNotifications flushNotifications;
    private volatile bool closed;
    private readonly InfoStream infoStream;
    private readonly LiveIndexWriterConfig config;
    private readonly AtomicInt32 numDocsInRAM = new AtomicInt32(0);
    // TODO: cut over to BytesRefHash in BufferedDeletes
    internal volatile DocumentsWriterDeleteQueue deleteQueue;
    private readonly DocumentsWriterFlushQueue ticketQueue = new DocumentsWriterFlushQueue();
    /*
     * we preserve changes during a full flush since IW might not check out before
     * we release all changes. NRT Readers otherwise suddenly return true from
     * isCurrent while there are actually changes currently committed. See also
     * #anyChanges() & #flushAllThreads
     */
    private volatile bool pendingChangesInCurrentFullFlush;
    internal readonly DocumentsWriterPerThreadPool perThreadPool;
    internal readonly DocumentsWriterFlushControl flushControl;
    internal DocumentsWriter(IFlushNotifications flushNotifications, int indexCreatedVersionMajor, AtomicInt64 pendingNumDocs, bool enableTestPoints, Func<string> segmentNameSupplier, LiveIndexWriterConfig config, Directory directoryOrig, Directory directory, FieldInfos.FieldNumbers globalFieldNumberMap)
    {
        this.config = config;
        this.infoStream = config.GetInfoStream();
        this.deleteQueue = new DocumentsWriterDeleteQueue(infoStream);
        this.perThreadPool = new DocumentsWriterPerThreadPool(() =>
        {
            FieldInfos.Builder infos = new FieldInfos.Builder(globalFieldNumberMap);
            return new DocumentsWriterPerThread(indexCreatedVersionMajor, segmentNameSupplier.Get(), directoryOrig, directory, config, deleteQueue, infos, pendingNumDocs, enableTestPoints);
        });
        this.pendingNumDocs = pendingNumDocs;
        flushControl = new DocumentsWriterFlushControl(this, config);
        this.flushNotifications = flushNotifications;
    }

    internal long DeleteQueries(params Query[] queries)
    {
        return ApplyDeleteOrUpdate((q) => q.AddDelete(queries));
    }

    internal long DeleteTerms(params Term[] terms)
    {
        return ApplyDeleteOrUpdate((q) => q.AddDelete(terms));
    }

    internal long UpdateDocValues(params DocValuesUpdate[] updates)
    {
        return ApplyDeleteOrUpdate((q) => q.AddDocValuesUpdates(updates));
    }

    private long ApplyDeleteOrUpdate(ToLongFunction<DocumentsWriterDeleteQueue> function)
    {
        lock (this)
        {
            // This method is synchronized to make sure we don't replace the deleteQueue while applying this
            // update / delete
            // otherwise we might lose an update / delete if this happens concurrently to a full flush.
            DocumentsWriterDeleteQueue deleteQueue = this.deleteQueue;
            long seqNo = function(deleteQueue);
            flushControl.DoOnDelete();
            if (ApplyAllDeletes())
            {
                seqNo = -seqNo;
            }

            return seqNo;
        }
    }

    /// <summary>
    /// If buffered deletes are using too much heap, resolve them and write disk and return true.
    /// </summary>
    private bool ApplyAllDeletes()
    {
        DocumentsWriterDeleteQueue deleteQueue = this.deleteQueue;
        // Check the applyAllDeletes flag first. This helps exit early most of the time without checking
        // isFullFlush(), which takes a lock and introduces contention on small documents that are quick
        // to index.
        if (flushControl.GetApplyAllDeletes() && flushControl.IsFullFlush() == false && deleteQueue.IsOpen() && flushControl.GetAndResetApplyAllDeletes())
        {
            if (ticketQueue.AddTicket(() => MaybeFreezeGlobalBuffer(deleteQueue)) != null)
            {
                // apply deletes event forces a purge
                flushNotifications.OnDeletesApplied();
                return true;
            }
        }

        return false;
    }

    internal void PurgeFlushTickets(bool forced, IOConsumer<DocumentsWriterFlushQueue.FlushTicket> consumer)
    {
        if (forced)
        {
            ticketQueue.ForcePurge(consumer);
        }
        else
        {
            ticketQueue.TryPurge(consumer);
        }
    }

    /// <summary>
    /// Returns how many docs are currently buffered in RAM.
    /// </summary>
    internal int GetNumDocs()
    {
        return numDocsInRAM.Get();
    }

    private void EnsureOpen()
    {
        if (closed)
        {
            throw new ObjectDisposedException("this DocumentsWriter is closed");
        }
    }

    /// <summary>
    /// Called if we hit an exception at a bad time (when updating the index files) and must discard
    /// all currently buffered docs. This resets our state, discarding any docs added since last flush.
    /// </summary>
    internal void Abort()
    {
        lock (this)
        {
            try
            {
                deleteQueue.Clear();
                if (infoStream.IsEnabled("DW"))
                {
                    infoStream.Message("DW", "abort");
                }

                foreach (DocumentsWriterPerThread perThread in perThreadPool.FilterAndLock((_) => true))
                {
                    try
                    {
                        AbortDocumentsWriterPerThread(perThread);
                    }
                    finally
                    {
                        perThread.Unlock();
                    }
                }

                flushControl.AbortPendingFlushes();
                flushControl.WaitForFlush();
                if (Asserts.Enabled && !(perThreadPool.Count() == 0))
                    throw new InvalidOperationException("There are still active DWPT in the pool: " + perThreadPool.Count());
                if (Asserts.Enabled && !(flushControl.GetFlushingBytes() == 0))
                    throw new InvalidOperationException("flushingBytes has unexpected value 0 != " + flushControl.GetFlushingBytes());
                if (Asserts.Enabled && !(flushControl.NetBytes() == 0))
                    throw new InvalidOperationException("netBytes has unexpected value 0 != " + flushControl.NetBytes());
                if (infoStream.IsEnabled("DW"))
                {
                    infoStream.Message("DW", "done abort success=true");
                }
            }
            catch (Exception)
            {
                if (infoStream.IsEnabled("DW"))
                {
                    infoStream.Message("DW", "done abort success=false");
                }

                throw;
            }
        }
    }

    internal bool FlushOneDWPT()
    {
        if (infoStream.IsEnabled("DW"))
        {
            infoStream.Message("DW", "startFlushOneDWPT");
        }

        if (MaybeFlush() == false)
        {
            DocumentsWriterPerThread documentsWriterPerThread = flushControl.CheckoutLargestNonPendingWriter();
            if (documentsWriterPerThread != null)
            {
                DoFlush(documentsWriterPerThread);
                return true;
            }

            return false;
        }

        return true;
    }

    /// <summary>
    /// Locks all currently active DWPT and aborts them. The returned Closeable should be closed once
    /// the locks for the aborted DWPTs can be released.
    /// </summary>
    internal IDisposable LockAndAbortAll()
    {
        lock (this)
        {
            if (infoStream.IsEnabled("DW"))
            {
                infoStream.Message("DW", "lockAndAbortAll");
            }

            // Make sure we move all pending tickets into the flush queue:
            ticketQueue.ForcePurge((ticket) =>
            {
                if (ticket.GetFlushedSegment() != null)
                {
                    pendingNumDocs.AddAndGet(-ticket.GetFlushedSegment().segmentInfo.info.MaxDoc());
                }
            });
            IList<DocumentsWriterPerThread> writers = new List<DocumentsWriterPerThread>();
            AtomicBoolean released = new AtomicBoolean(false);
            IDisposable release = WrapperUtils.Create(() =>
            {
                // we return this closure to unlock all writers once done
                // or if hit an exception below in the try block.
                // we can't assign this later otherwise the ref can't be final
                if (released.CompareAndSet(false, true))
                {
                    // only once
                    if (infoStream.IsEnabled("DW"))
                    {
                        infoStream.Message("DW", "unlockAllAbortedThread");
                    }

                    perThreadPool.UnlockNewWriters();
                    foreach (DocumentsWriterPerThread writer in writers)
                    {
                        writer.Unlock();
                    }
                }
            });
            try
            {
                deleteQueue.Clear();
                perThreadPool.LockNewWriters();
                writers.AddAll(perThreadPool.FilterAndLock((_) => true));
                foreach (DocumentsWriterPerThread perThread in writers)
                {
                    if (Asserts.Enabled && !perThread.IsHeldByCurrentThread())
                        throw new InvalidOperationException("perThread.IsHeldByCurrentThread()");
                    AbortDocumentsWriterPerThread(perThread);
                }

                deleteQueue.Clear();
                // jump over any possible in flight ops:
                deleteQueue.SkipSequenceNumbers(perThreadPool.Count() + 1);
                flushControl.AbortPendingFlushes();
                flushControl.WaitForFlush();
                if (infoStream.IsEnabled("DW"))
                {
                    infoStream.Message("DW", "finished lockAndAbortAll success=true");
                }

                return release;
            }
            catch (Exception t)
            {
                if (infoStream.IsEnabled("DW"))
                {
                    infoStream.Message("DW", "finished lockAndAbortAll success=false");
                }

                try
                {
                    // if something happens here we unlock all states again
                    release.Dispose();
                }
                catch (Exception t1)
                {
                    t.AddSuppressed(t1);
                }

                throw;
            }
        }
    }

    /// <summary>
    /// Returns how many documents were aborted.
    /// </summary>
    private void AbortDocumentsWriterPerThread(DocumentsWriterPerThread perThread)
    {
        if (Asserts.Enabled && !perThread.IsHeldByCurrentThread())
            throw new InvalidOperationException("perThread.IsHeldByCurrentThread()");
        try
        {
            SubtractFlushedNumDocs(perThread.GetNumDocsInRAM());
            perThread.Abort();
        }
        finally
        {
            flushControl.DoOnAbort(perThread);
        }
    }

    /// <summary>
    /// returns the maximum sequence number for all previously completed operations
    /// </summary>
    internal long GetMaxCompletedSequenceNumber()
    {
        return deleteQueue.GetMaxCompletedSeqNo();
    }

    internal bool AnyChanges()
    {
        /*
         * changes are either in a DWPT or in the deleteQueue.
         * yet if we currently flush deletes and / or dwpt there
         * could be a window where all changes are in the ticket queue
         * before they are published to the IW. ie we need to check if the
         * ticket queue has any tickets.
         */
        bool anyChanges = numDocsInRAM.Get() != 0 || AnyDeletions() || ticketQueue.HasTickets() || pendingChangesInCurrentFullFlush;
        if (infoStream.IsEnabled("DW") && anyChanges)
        {
            infoStream.Message("DW", "anyChanges? numDocsInRam=" + numDocsInRAM.Get() + " deletes=" + AnyDeletions() + " hasTickets:" + ticketQueue.HasTickets() + " pendingChangesInFullFlush: " + pendingChangesInCurrentFullFlush);
        }

        return anyChanges;
    }

    internal int GetBufferedDeleteTermsSize()
    {
        return deleteQueue.GetBufferedUpdatesTermsSize();
    }

    internal bool AnyDeletions()
    {
        return deleteQueue.AnyChanges();
    }

    public void Dispose()
    {
        closed = true;
        IOUtils.Dispose(flushControl, perThreadPool);
    }

    private bool PreUpdate()
    {
        EnsureOpen();
        bool hasEvents = false;
        while (flushControl.AnyStalledThreads() || (config.checkPendingFlushOnUpdate && flushControl.NumQueuedFlushes() > 0))
        {
            // Help out flushing any queued DWPTs so we can un-stall:
            // Try pickup pending threads here if possible
            // no need to loop over the next pending flushes... doFlush will take care of this
            hasEvents |= MaybeFlush();
            // block if stalled
            flushControl.WaitIfStalled();
        }

        return hasEvents;
    }

    private bool PostUpdate(DocumentsWriterPerThread flushingDWPT, bool hasEvents)
    {
        hasEvents |= ApplyAllDeletes();
        if (flushingDWPT != null)
        {
            DoFlush(flushingDWPT);
            hasEvents = true;
        }
        else if (config.checkPendingFlushOnUpdate)
        {
            hasEvents |= MaybeFlush();
        }

        return hasEvents;
    }

    internal long UpdateDocuments(IEnumerable<IEnumerable<IIndexableField>> docs, DocumentsWriterDeleteQueue.INode delNode)
    {
        bool hasEvents = PreUpdate();
        DocumentsWriterPerThread dwpt = flushControl.ObtainAndLock();
        DocumentsWriterPerThread flushingDWPT;
        long seqNo;
        try
        {
            // This must happen after we've pulled the DWPT because IW.close
            // waits for all DWPT to be released:
            EnsureOpen();
            try
            {
                seqNo = dwpt.UpdateDocuments(docs, delNode, flushNotifications, () => numDocsInRAM.IncrementAndGet());
            }
            finally
            {
                if (dwpt.IsAborted())
                {
                    flushControl.DoOnAbort(dwpt);
                }
            }

            flushingDWPT = flushControl.DoAfterDocument(dwpt);
        }
        finally
        {
            // If a flush is occurring, we don't want to allow this dwpt to be reused
            // If it is aborted, we shouldn't allow it to be reused
            // If the deleteQueue is advanced, this means the maximum seqNo has been set and it cannot be
            // reused
            lock (flushControl)
            {
                if (dwpt.IsFlushPending() || dwpt.IsAborted() || dwpt.IsQueueAdvanced())
                {
                    dwpt.Unlock();
                }
                else
                {
                    perThreadPool.MarksAsFreeAndUnlock(dwpt);
                }
            }

            if (Asserts.Enabled && !(dwpt.IsHeldByCurrentThread() == false))
                throw new InvalidOperationException("we didn't release the dwpt even on abort");
        }

        if (PostUpdate(flushingDWPT, hasEvents))
        {
            seqNo = -seqNo;
        }

        return seqNo;
    }

    internal long UpdateBatch(ColumnBatch columnBatch, DocumentsWriterDeleteQueue.INode delNode)
    {
        bool hasEvents = PreUpdate();
        DocumentsWriterPerThread dwpt = flushControl.ObtainAndLock();
        DocumentsWriterPerThread flushingDWPT;
        long seqNo;
        try
        {
            // This must happen after we've pulled the DWPT because IW.close
            // waits for all DWPT to be released:
            EnsureOpen();
            try
            {
                seqNo = dwpt.UpdateBatch(columnBatch, delNode, flushNotifications, (v) => numDocsInRAM.AddAndGet(v));
            }
            finally
            {
                if (dwpt.IsAborted())
                {
                    flushControl.DoOnAbort(dwpt);
                }
            }

            flushingDWPT = flushControl.DoAfterDocument(dwpt);
        }
        finally
        {
            lock (flushControl)
            {
                if (dwpt.IsFlushPending() || dwpt.IsAborted() || dwpt.IsQueueAdvanced())
                {
                    dwpt.Unlock();
                }
                else
                {
                    perThreadPool.MarksAsFreeAndUnlock(dwpt);
                }
            }

            if (Asserts.Enabled && !(dwpt.IsHeldByCurrentThread() == false))
                throw new InvalidOperationException("we didn't release the dwpt even on abort");
        }

        if (PostUpdate(flushingDWPT, hasEvents))
        {
            seqNo = -seqNo;
        }

        return seqNo;
    }

    private bool MaybeFlush()
    {
        DocumentsWriterPerThread flushingDWPT = flushControl.NextPendingFlush();
        if (flushingDWPT != null)
        {
            DoFlush(flushingDWPT);
            return true;
        }

        return false;
    }

    private void DoFlush(DocumentsWriterPerThread flushingDWPT)
    {
        if (Asserts.Enabled && !(flushingDWPT != null))
            throw new InvalidOperationException("Flushing DWPT must not be null");
        do
        {
            if (Asserts.Enabled && !(flushingDWPT.HasFlushed() == false))
                throw new InvalidOperationException("flushingDWPT.HasFlushed()==false");
            DocumentsWriterFlushQueue.FlushTicket ticket = null;
            try
            {
                if (Asserts.Enabled && !(currentFullFlushDelQueue == null || flushingDWPT.deleteQueue == currentFullFlushDelQueue))
                    throw new InvalidOperationException("expected: " + currentFullFlushDelQueue + " but was: " + flushingDWPT.deleteQueue + " " + flushControl.IsFullFlush());
                /*
                 * Since with DWPT the flush process is concurrent and several DWPT
                 * could flush at the same time we must maintain the order of the
                 * flushes before we can apply the flushed segment and the frozen global
                 * deletes it is buffering. The reason for this is that the global
                 * deletes mark a certain point in time where we took a DWPT out of
                 * rotation and freeze the global deletes.
                 *
                 * Example: A flush 'A' starts and freezes the global deletes, then
                 * flush 'B' starts and freezes all deletes occurred since 'A' has
                 * started. if 'B' finishes before 'A' we need to wait until 'A' is done
                 * otherwise the deletes frozen by 'B' are not applied to 'A' and we
                 * might miss to delete documents in 'A'.
                 */
                try
                {
                    if (Asserts.Enabled && !AssertTicketQueueModification(flushingDWPT.deleteQueue))
                        throw new InvalidOperationException("AssertTicketQueueModification(flushingDWPT.deleteQueue)");
                    DocumentsWriterPerThread dwpt = flushingDWPT;
                    // Each flush is assigned a ticket in the order they acquire the ticketQueue lock
                    ticket = ticketQueue.AddTicket(() => new DocumentsWriterFlushQueue.FlushTicket(dwpt.PrepareFlush(), true));
                    int flushingDocsInRam = flushingDWPT.GetNumDocsInRAM();
                    bool dwptSuccess = false;
                    try
                    {
                        // flush concurrently without locking
                        DocumentsWriterPerThread.FlushedSegment newSegment = flushingDWPT.Flush(flushNotifications);
                        ticketQueue.AddSegment(ticket, newSegment);
                        dwptSuccess = true;
                    }
                    finally
                    {
                        SubtractFlushedNumDocs(flushingDocsInRam);
                        if (flushingDWPT.PendingFilesToDelete().IsEmpty() == false)
                        {
                            HashSet<string> files = flushingDWPT.PendingFilesToDelete();
                            flushNotifications.DeleteUnusedFiles(files);
                        }

                        if (dwptSuccess == false)
                        {
                            flushNotifications.FlushFailed(flushingDWPT.GetSegmentInfo());
                        }
                    } // flush was successful once we reached this point - new seg. has been assigned to the
                      // ticket!
                }
                catch (Exception)
                {
                    if (ticket != null)
                    {
                        // In the case of a failure make sure we are making progress and
                        // apply all the deletes since the segment flush failed since the flush
                        // ticket could hold global deletes see FlushTicket#canPublish()
                        ticketQueue.MarkTicketFailed(ticket);
                    }

                    throw;
                }

                /*
                 * Now we are done and try to flush the ticket queue if the head of the
                 * queue has already finished the flush.
                 */
                if (ticketQueue.GetTicketCount() >= perThreadPool.Count())
                {
                    // This means there is a backlog: the one
                    // thread in innerPurge can't keep up with all
                    // other threads flushing segments.  In this case
                    // we forcefully stall the producers.
                    flushNotifications.OnTicketBacklog();
                }
            }
            finally
            {
                flushControl.DoAfterFlush(flushingDWPT);
            }
        }
        while ((flushingDWPT = flushControl.NextPendingFlush()) != null);
        flushNotifications.AfterSegmentsFlushed();
    }

    internal long GetNextSequenceNumber()
    {
        lock (this)
        {
            // this must be synced otherwise the delete queue might change concurrently
            return deleteQueue.GetNextSequenceNumber();
        }
    }

    internal long ResetDeleteQueue(int maxNumPendingOps)
    {
        lock (this)
        {
            DocumentsWriterDeleteQueue newQueue = deleteQueue.AdvanceQueue(maxNumPendingOps);
            if (Asserts.Enabled && !deleteQueue.IsAdvanced())
                throw new InvalidOperationException("deleteQueue.IsAdvanced()");
            if (Asserts.Enabled && !(newQueue.IsAdvanced() == false))
                throw new InvalidOperationException("newQueue.IsAdvanced()==false");
            if (Asserts.Enabled && !(deleteQueue.GetLastSequenceNumber() <= newQueue.GetLastSequenceNumber()))
                throw new InvalidOperationException("deleteQueue.GetLastSequenceNumber()<=newQueue.GetLastSequenceNumber()");
            if (Asserts.Enabled && !(deleteQueue.GetMaxSeqNo() <= newQueue.GetLastSequenceNumber()))
                throw new InvalidOperationException("maxSeqNo: " + deleteQueue.GetMaxSeqNo() + " vs. " + newQueue.GetLastSequenceNumber());
            long oldMaxSeqNo = deleteQueue.GetMaxSeqNo();
            deleteQueue = newQueue;
            return oldMaxSeqNo;
        }
    }

    internal interface IFlushNotifications
    {
        /// <summary>
        /// Called when files were written to disk that are not used anymore. It's the implementation's
        /// responsibility to clean these files up
        /// </summary>
        void DeleteUnusedFiles(ICollection<string> files);
        /// <summary>
        /// Called when a segment failed to flush.
        /// </summary>
        void FlushFailed(SegmentInfo info);
        /// <summary>
        /// Called after one or more segments were flushed to disk.
        /// </summary>
        void AfterSegmentsFlushed();
        /// <summary>
        /// Should be called if a flush or an indexing operation caused a tragic / unrecoverable event.
        /// </summary>
        void OnTragicEvent(Exception @event, string message);
        /// <summary>
        /// Called once deletes have been applied either after a flush or on a deletes call
        /// </summary>
        void OnDeletesApplied();
        /// <summary>
        /// Called once the DocumentsWriter ticket queue has a backlog. This means there is an inner
        /// thread that tries to publish flushed segments but can't keep up with the other threads
        /// flushing new segments. This likely requires other thread to forcefully purge the buffer to
        /// help publishing. This can't be done in-place since we might hold index writer locks when this
        /// is called. The caller must ensure that the purge happens without an index writer lock being
        /// held.
        /// </summary>
        /// <seealso cref="DocumentsWriter.PurgeFlushTickets(bool, IOConsumer{DocumentsWriterFlushQueue.FlushTicket})"/>
        void OnTicketBacklog();
    }

    internal void SubtractFlushedNumDocs(int numFlushed)
    {
        int oldValue = numDocsInRAM.Get();
        while (numDocsInRAM.CompareAndSet(oldValue, oldValue - numFlushed) == false)
        {
            oldValue = numDocsInRAM.Get();
        }

        if (Asserts.Enabled && !(numDocsInRAM.Get() >= 0))
            throw new InvalidOperationException("numDocsInRAM.Get()>=0");
    }

    // for asserts
    private volatile DocumentsWriterDeleteQueue currentFullFlushDelQueue = null;
    // for asserts
    private bool SetFlushingDeleteQueue(DocumentsWriterDeleteQueue session)
    {
        lock (this)
        {
            if (Asserts.Enabled && !(currentFullFlushDelQueue == null || currentFullFlushDelQueue.IsOpen() == false))
                throw new InvalidOperationException("Can not replace a full flush queue if the queue is not closed");
            currentFullFlushDelQueue = session;
            return true;
        }
    }

    private bool AssertTicketQueueModification(DocumentsWriterDeleteQueue deleteQueue)
    {
        // assign it then we don't need to sync on DW
        DocumentsWriterDeleteQueue currentFullFlushDelQueue = this.currentFullFlushDelQueue;
        if (Asserts.Enabled && !(currentFullFlushDelQueue == null || currentFullFlushDelQueue == deleteQueue))
            throw new InvalidOperationException("only modifications from the current flushing queue are permitted while doing a full flush");
        return true;
    }

    /*
     * FlushAllThreads is synced by IW fullFlushLock. Flushing all threads is a
     * two stage operation; the caller must ensure (in try/finally) that finishFlush
     * is called after this method, to release the flush lock in DWFlushControl
     */
    internal long FlushAllThreads()
    {
        DocumentsWriterDeleteQueue flushingDeleteQueue;
        if (infoStream.IsEnabled("DW"))
        {
            infoStream.Message("DW", "startFullFlush");
        }

        long seqNo;
        lock (this)
        {
            pendingChangesInCurrentFullFlush = AnyChanges();
            flushingDeleteQueue = deleteQueue;
            /* Cutover to a new delete queue.  This must be synced on the flush control
             * otherwise a new DWPT could sneak into the loop with an already flushing
             * delete queue */
            // swaps this.deleteQueue synced on FlushControl
            seqNo = flushControl.MarkForFullFlush();
            if (Asserts.Enabled && !SetFlushingDeleteQueue(flushingDeleteQueue))
                throw new InvalidOperationException("SetFlushingDeleteQueue(flushingDeleteQueue)");
        }

        if (Asserts.Enabled && !(currentFullFlushDelQueue != null))
            throw new InvalidOperationException("currentFullFlushDelQueue!=null");
        if (Asserts.Enabled && !(currentFullFlushDelQueue != deleteQueue))
            throw new InvalidOperationException("currentFullFlushDelQueue!=deleteQueue");
        bool anythingFlushed = false;
        try
        {
            anythingFlushed |= MaybeFlush();
            // If a concurrent flush is still in flight wait for it
            flushControl.WaitForFlush();
            if (anythingFlushed == false && flushingDeleteQueue.AnyChanges())
            {
                // apply deletes if we did not flush any document
                if (infoStream.IsEnabled("DW"))
                {
                    infoStream.Message("DW", Thread.CurrentThread.GetName() + ": flush naked frozen global deletes");
                }

                if (Asserts.Enabled && !AssertTicketQueueModification(flushingDeleteQueue))
                    throw new InvalidOperationException("AssertTicketQueueModification(flushingDeleteQueue)");
                ticketQueue.AddTicket(() => MaybeFreezeGlobalBuffer(flushingDeleteQueue));
            }

            // we can't assert that we don't have any tickets in the queue since we might add a
            // DocumentsWriterDeleteQueue
            // concurrently if we have very small ram buffers this happens quite frequently
            if (Asserts.Enabled && !(!flushingDeleteQueue.AnyChanges()))
                throw new InvalidOperationException("!flushingDeleteQueue.AnyChanges()");
        }
        finally
        {
            if (Asserts.Enabled && !(flushingDeleteQueue == currentFullFlushDelQueue))
                throw new InvalidOperationException("flushingDeleteQueue==currentFullFlushDelQueue");
            flushingDeleteQueue.Dispose(); // all DWPT have been processed and this queue has been fully flushed to the
                                           // ticket-queue
        }

        if (anythingFlushed)
        {
            return -seqNo;
        }
        else
        {
            return seqNo;
        }
    }

    private DocumentsWriterFlushQueue.FlushTicket MaybeFreezeGlobalBuffer(DocumentsWriterDeleteQueue deleteQueue)
    {
        FrozenBufferedUpdates frozenBufferedUpdates = deleteQueue.MaybeFreezeGlobalBuffer();
        if (frozenBufferedUpdates != null)
        {
            // no need to publish anything if we don't have any frozen updates
            return new DocumentsWriterFlushQueue.FlushTicket(frozenBufferedUpdates, false);
        }

        return null;
    }

    internal void FinishFullFlush(bool success)
    {
        try
        {
            if (infoStream.IsEnabled("DW"))
            {
                infoStream.Message("DW", Thread.CurrentThread.GetName() + " finishFullFlush success=" + success);
            }

            if (Asserts.Enabled && !SetFlushingDeleteQueue(null))
                throw new InvalidOperationException("SetFlushingDeleteQueue(null)");
            if (success)
            {
                // Release the flush lock
                flushControl.FinishFullFlush();
            }
            else
            {
                flushControl.AbortFullFlushes();
            }
        }
        finally
        {
            pendingChangesInCurrentFullFlush = false;
            // make sure we do execute this since we block applying deletes during full
            ApplyAllDeletes(); // flush
        }
    }

    public long RamBytesUsed()
    {
        return flushControl.RamBytesUsed();
    }

    /// <summary>
    /// <para>
    /// Returns the number of bytes currently being flushed
    /// </para>
    /// <para>
    /// This is a subset of the value returned by <see cref="RamBytesUsed()"/>
    /// </para>
    /// </summary>
    internal long GetFlushingBytes()
    {
        return flushControl.GetFlushingBytes();
    }
}
