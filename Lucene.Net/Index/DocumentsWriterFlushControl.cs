using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
internal sealed class DocumentsWriterFlushControl : Accountable, IDisposable
{
    private readonly long hardMaxBytesPerDWPT;
    private long activeBytes = 0;
    private volatile long flushBytes = 0;
    private volatile int numPending = 0;
    // only with assert
    private int numDocsSinceStalled = 0;
    private readonly AtomicBoolean flushDeletes = new AtomicBoolean(false);
    private bool fullFlush = false;
    // only for assertion that we don't get stale DWPTs from the pool
    private bool fullFlushMarkDone = false;
    // threads) to help flushing
    private readonly Queue<DocumentsWriterPerThread> flushQueue = new LinkedList();
    // only for safety reasons if a DWPT is close to the RAM limit
    private readonly Queue<DocumentsWriterPerThread> blockedFlushes = new LinkedList();
    // polling the flushQueue
    private readonly IList<DocumentsWriterPerThread> flushingWriters = new List();
    private double maxConfiguredRamBuffer = 0;
    // only with assert
    private long peakActiveBytes = 0;
    // only with assert
    private long peakFlushBytes = 0;
    // only with assert
    private long peakNetBytes = 0;
    // only with assert
    private long peakDelta = 0;
    // only with assert
    private bool flushByRAMWasDisabled;
    internal readonly DocumentsWriterStallControl stallControl = new DocumentsWriterStallControl();
    private readonly DocumentsWriterPerThreadPool perThreadPool;
    private readonly FlushPolicy flushPolicy;
    private bool closed = false;
    private readonly DocumentsWriter documentsWriter;
    private readonly LiveIndexWriterConfig config;
    private readonly InfoStream infoStream;
    internal DocumentsWriterFlushControl(DocumentsWriter documentsWriter, LiveIndexWriterConfig config)
    {
        this.infoStream = config.GetInfoStream();
        this.perThreadPool = documentsWriter.perThreadPool;
        this.flushPolicy = config.GetFlushPolicy();
        this.config = config;
        this.hardMaxBytesPerDWPT = config.GetRAMPerThreadHardLimitMB() * 1024 * 1024;
        this.documentsWriter = documentsWriter;
    }

    public long ActiveBytes()
    {
        lock (this)
        {
            return activeBytes;
        }
    }

    internal long GetFlushingBytes()
    {
        return flushBytes;
    }

    internal long NetBytes()
    {
        lock (this)
        {
            return flushBytes + activeBytes;
        }
    }

    private long StallLimitBytes()
    {
        double maxRamMB = config.GetRAMBufferSizeMB();
        return maxRamMB != IndexWriterConfig.DISABLE_AUTO_FLUSH ? (long)((2 * (maxRamMB * 1024 * 1024))) : long.MaxValue;
    }

    private bool AssertMemory()
    {
        double maxRamMB = config.GetRAMBufferSizeMB();
        // IWC's maxRAMBufferSizeMB:
        if (maxRamMB != IndexWriterConfig.DISABLE_AUTO_FLUSH && flushByRAMWasDisabled == false)
        {
            // for this assert we must be tolerant to ram buffer changes!
            maxConfiguredRamBuffer = Math.Max(maxRamMB, maxConfiguredRamBuffer);
            long ram = flushBytes + activeBytes;
            long ramBufferBytes = (long)((maxConfiguredRamBuffer * 1024 * 1024));
            // peak document
            long expected = (2 * ramBufferBytes) + ((numPending + NumFlushingDWPT() + NumBlockedFlushes()) * peakDelta) + (numDocsSinceStalled * peakDelta);
            // consumption
            if (peakDelta < (ramBufferBytes >> 1))
            {
                /*
                 * if we are indexing with very low maxRamBuffer like 0.1MB memory can
                 * easily overflow if we check out some DWPT based on docCount and have
                 * several DWPT in flight indexing large documents (compared to the ram
                 * buffer). This means that those DWPT and their threads will not hit
                 * the stall control before asserting the memory which would in turn
                 * fail. To prevent this we only assert if the largest document seen
                 * is smaller than the 1/2 of the maxRamBufferMB
                 */
                if (!(ram <= expected))
                    throw new InvalidOperationException("actual mem: " + ram + " byte, expected mem: " + expected + " byte, flush mem: " + flushBytes + ", active mem: " + activeBytes + ", pending DWPT: " + numPending + ", flushing DWPT: " + NumFlushingDWPT() + ", blocked DWPT: " + NumBlockedFlushes() + ", peakDelta mem: " + peakDelta + " bytes, ramBufferBytes=" + ramBufferBytes + ", maxConfiguredRamBuffer=" + maxConfiguredRamBuffer);
            }
        }
        else
        {
            flushByRAMWasDisabled = true;
        }

        return true;
    }

    // only for asserts
    private bool UpdatePeaks(long delta)
    {
        peakActiveBytes = Math.Max(peakActiveBytes, activeBytes);
        peakFlushBytes = Math.Max(peakFlushBytes, flushBytes);
        peakNetBytes = Math.Max(peakNetBytes, NetBytes());
        peakDelta = Math.Max(peakDelta, delta);
        return true;
    }

    /// <summary>
    /// Return the smallest number of bytes that we would like to make sure to not miss from the global
    /// RAM accounting.
    /// </summary>
    private long RamBufferGranularity()
    {
        double ramBufferSizeMB = config.GetRAMBufferSizeMB();
        if (ramBufferSizeMB == IndexWriterConfig.DISABLE_AUTO_FLUSH)
        {
            ramBufferSizeMB = config.GetRAMPerThreadHardLimitMB();
        }

        // No more than ~0.1% of the RAM buffer size.
        long granularity = (long)((ramBufferSizeMB * 1024));
        // the global RAM buffer accounting.
        granularity = Math.Min(granularity, 16 * 1024);
        return granularity;
    }

    internal DocumentsWriterPerThread DoAfterDocument(DocumentsWriterPerThread perThread)
    {
        long delta = perThread.GetCommitLastBytesUsedDelta();
        // we skip ram accounting unless the DWPT accumulated enough ram to be worthwhile
        if (config.GetMaxBufferedDocs() == IndexWriterConfig.DISABLE_AUTO_FLUSH && delta < RamBufferGranularity())
        {
            // Skip accounting for now, we'll come back to it later when the delta is bigger
            return null;
        }

        lock (this)
        {
            // In the future we can clean this up to be more intuitive.
            perThread.CommitLastBytesUsed(delta);
            try
            {
                /*
                 * We need to differentiate here if we are pending since setFlushPending
                 * moves the perThread memory to the flushBytes and we could be set to
                 * pending during a delete
                 */
                if (perThread.IsFlushPending())
                {
                    flushBytes += delta;
                    if (!(UpdatePeaks(delta)))
                        throw new InvalidOperationException();
                }
                else
                {
                    activeBytes += delta;
                    if (!(UpdatePeaks(delta)))
                        throw new InvalidOperationException();
                    flushPolicy.OnChange(this, perThread);
                    if (!perThread.IsFlushPending() && perThread.RamBytesUsed() > hardMaxBytesPerDWPT)
                    {
                        // is super important since we can not address more than 2048 MB per DWPT
                        SetFlushPending(perThread);
                    }
                }

                return Checkout(perThread, false);
            }
            finally
            {
                bool stalled = UpdateStallState();
                if (!(AssertNumDocsSinceStalled(stalled) && AssertMemory()))
                    throw new InvalidOperationException();
            }
        }
    }

    private DocumentsWriterPerThread Checkout(DocumentsWriterPerThread perThread, bool markPending)
    {
        if (!(Thread.HoldsLock(this)))
            throw new InvalidOperationException();
        if (fullFlush)
        {
            if (perThread.IsFlushPending())
            {
                CheckoutAndBlock(perThread);
                return NextPendingFlush();
            }
        }
        else
        {
            if (markPending)
            {
                if (!(perThread.IsFlushPending() == false))
                    throw new InvalidOperationException();
                SetFlushPending(perThread);
            }

            if (perThread.IsFlushPending())
            {
                return CheckOutForFlush(perThread);
            }
        }

        return null;
    }

    private bool AssertNumDocsSinceStalled(bool stalled)
    {
        /*
         *  updates the number of documents "finished" while we are in a stalled state.
         *  this is important for asserting memory upper bounds since it corresponds
         *  to the number of threads that are in-flight and crossed the stall control
         *  check before we actually stalled.
         *  see #assertMemory()
         */
        if (stalled)
        {
            numDocsSinceStalled++;
        }
        else
        {
            numDocsSinceStalled = 0;
        }

        return true;
    }

    internal void DoAfterFlush(DocumentsWriterPerThread dwpt)
    {
        lock (this)
        {
            if (!(flushingWriters.Contains(dwpt)))
                throw new InvalidOperationException();
            try
            {
                flushingWriters.Remove(dwpt);
                flushBytes -= dwpt.GetLastCommittedBytesUsed();
                if (!(AssertMemory()))
                    throw new InvalidOperationException();
            }
            finally
            {
                try
                {
                    UpdateStallState();
                }
                finally
                {
                    NotifyAll();
                }
            }
        }
    }

    private long stallStartNS;
    private bool UpdateStallState()
    {
        if (!(Thread.HoldsLock(this)))
            throw new InvalidOperationException();
        long limit = StallLimitBytes();
        /*
         * we block indexing threads if net byte grows due to slow flushes
         * yet, for small ram buffers and large documents we can easily
         * reach the limit without any ongoing flushes. we need to ensure
         * that we don't stall/block if an ongoing or pending flush can
         * not free up enough memory to release the stall lock.
         */
        bool stall = (activeBytes + flushBytes) > limit && activeBytes < limit && !closed;
        if (infoStream.IsEnabled("DWFC"))
        {
            if (stall != stallControl.AnyStalledThreads())
            {
                if (stall)
                {
                    infoStream.Message("DW", String.Format(Locale.ROOT, "now stalling flushes: netBytes: %.1f MB flushBytes: %.1f MB fullFlush: %b", NetBytes() / 1024 / 1024, GetFlushingBytes() / 1024 / 1024, fullFlush));
                    stallStartNS = System.NanoTime();
                }
                else
                {
                    infoStream.Message("DW", String.Format(Locale.ROOT, "done stalling flushes for %.1f msec: netBytes: %.1f MB flushBytes: %.1f MB fullFlush: %b", (System.NanoTime() - stallStartNS) / (double)(TimeUnit.MILLISECONDS.ToNanos(1)), NetBytes() / 1024 / 1024, GetFlushingBytes() / 1024 / 1024, fullFlush));
                }
            }
        }

        stallControl.UpdateStalled(stall);
        return stall;
    }

    public void WaitForFlush()
    {
        lock (this)
        {
            while (flushingWriters.Count != 0)
            {
                try
                {
                    this.Wait();
                }
                catch (InterruptedException e)
                {
                    throw new ThreadInterruptedException(e);
                }
            }
        }
    }

    /// <summary>
    /// Sets flush pending state on the given {@link DocumentsWriterPerThread}. The {@link
    /// DocumentsWriterPerThread} must have indexed at least on Document and must not be already
    /// pending.
    /// </summary>
    public void SetFlushPending(DocumentsWriterPerThread perThread)
    {
        lock (this)
        {
            if (!(!perThread.IsFlushPending()))
                throw new InvalidOperationException();
            if (perThread.GetNumDocsInRAM() > 0)
            {
                // write access synced
                perThread.SetFlushPending();
                long bytes = perThread.GetLastCommittedBytesUsed();
                flushBytes += bytes;
                activeBytes -= bytes;
                // write access synced
                numPending++;
                if (!(AssertMemory()))
                    throw new InvalidOperationException();
            }
        }
    }

    internal void DoOnAbort(DocumentsWriterPerThread perThread)
    {
        lock (this)
        {
            try
            {
                if (!(perThreadPool.IsRegistered(perThread)))
                    throw new InvalidOperationException();
                if (!(perThread.IsHeldByCurrentThread()))
                    throw new InvalidOperationException();
                if (perThread.IsFlushPending())
                {
                    flushBytes -= perThread.GetLastCommittedBytesUsed();
                }
                else
                {
                    activeBytes -= perThread.GetLastCommittedBytesUsed();
                }

                if (!(AssertMemory()))
                    throw new InvalidOperationException();
            }
            finally
            {
                UpdateStallState();
                bool checkedOut = perThreadPool.Checkout(perThread);
                if (!(checkedOut))
                    throw new InvalidOperationException();
            }
        }
    }

    /// <summary>
    /// To be called only by the owner of this object's monitor lock
    /// </summary>
    private void CheckoutAndBlock(DocumentsWriterPerThread perThread)
    {
        if (!(Thread.HoldsLock(this)))
            throw new InvalidOperationException();
        if (!(perThreadPool.IsRegistered(perThread)))
            throw new InvalidOperationException();
        if (!(perThread.IsHeldByCurrentThread()))
            throw new InvalidOperationException();
        if (!(perThread.IsFlushPending()))
            throw new InvalidOperationException("can not block non-pending threadstate");
        if (!(fullFlush))
            throw new InvalidOperationException("can not block if fullFlush == false");
        // write access synced
        numPending--;
        blockedFlushes.Add(perThread);
        bool checkedOut = perThreadPool.Checkout(perThread);
        if (!(checkedOut))
            throw new InvalidOperationException();
    }

    private DocumentsWriterPerThread CheckOutForFlush(DocumentsWriterPerThread perThread)
    {
        lock (this)
        {
            if (!(Thread.HoldsLock(this)))
                throw new InvalidOperationException();
            if (!(perThread.IsFlushPending()))
                throw new InvalidOperationException();
            if (!(perThread.IsHeldByCurrentThread()))
                throw new InvalidOperationException();
            if (!(perThreadPool.IsRegistered(perThread)))
                throw new InvalidOperationException();
            try
            {
                AddFlushingDWPT(perThread);
                // write access synced
                numPending--;
                bool checkedOut = perThreadPool.Checkout(perThread);
                if (!(checkedOut))
                    throw new InvalidOperationException();
                return perThread;
            }
            finally
            {
                UpdateStallState();
            }
        }
    }

    private void AddFlushingDWPT(DocumentsWriterPerThread perThread)
    {
        if (!(flushingWriters.Contains(perThread) == false))
            throw new InvalidOperationException("DWPT is already flushing");
        // Record the flushing DWPT to reduce flushBytes in doAfterFlush
        flushingWriters.Add(perThread);
    }

    public override string ToString()
    {
        return "DocumentsWriterFlushControl [activeBytes=" + activeBytes + ", flushBytes=" + flushBytes + "]";
    }

    internal DocumentsWriterPerThread NextPendingFlush()
    {
        int numPending;
        bool fullFlush;
        lock (this)
        {
            DocumentsWriterPerThread poll;
            if ((poll = flushQueue.Poll()) != null)
            {
                UpdateStallState();
                return poll;
            }

            fullFlush = this.fullFlush;
            numPending = this.numPending;
        }

        if (numPending > 0 && fullFlush == false)
        {
            // don't check if we are doing a full flush
            foreach (DocumentsWriterPerThread next in perThreadPool)
            {
                if (next.IsFlushPending())
                {
                    if (next.TryLock())
                    {
                        try
                        {
                            if (perThreadPool.IsRegistered(next))
                            {
                                return CheckOutForFlush(next);
                            }
                        }
                        finally
                        {
                            next.Unlock();
                        }
                    }
                }
            }
        }

        return null;
    }

    public void Dispose()
    {
        lock (this)
        {
            // etc.
            closed = true;
        }
    }

    /// <summary>
    /// Returns an iterator that provides access to all currently active {@link
    /// DocumentsWriterPerThread}s
    /// </summary>
    public IEnumerator<DocumentsWriterPerThread> AllActiveWriters()
    {
        return perThreadPool.GetEnumerator();
    }

    internal void DoOnDelete()
    {
        lock (this)
        {
            // pass null this is a global delete no update
            flushPolicy.OnChange(this, null);
        }
    }

    /// <summary>
    /// Returns heap bytes currently consumed by buffered deletes/updates that would be freed if we
    /// pushed all deletes. This does not include bytes consumed by already pushed delete/update
    /// packets.
    /// </summary>
    public long GetDeleteBytesUsed()
    {
        return documentsWriter.deleteQueue.RamBytesUsed();
    }

    public long RamBytesUsed()
    {
        // TODO: improve this to return more detailed info?
        return GetDeleteBytesUsed() + NetBytes();
    }

    internal int NumFlushingDWPT()
    {
        lock (this)
        {
            return flushingWriters.Count;
        }
    }

    public bool GetAndResetApplyAllDeletes()
    {
        return flushDeletes.GetAndSet(false);
    }

    /// <summary>
    /// Check whether deletes need to be applied. This can be used as a pre-flight check before calling
    /// {@link #getAndResetApplyAllDeletes()} to make sure that a single thread applies deletes.
    /// </summary>
    public bool GetApplyAllDeletes()
    {
        return flushDeletes.Get();
    }

    public void SetApplyAllDeletes()
    {
        flushDeletes.Set(true);
    }

    internal DocumentsWriterPerThread ObtainAndLock()
    {
        while (closed == false)
        {
            DocumentsWriterPerThread perThread = perThreadPool.GetAndLock();
            if (perThread.deleteQueue == documentsWriter.deleteQueue)
            {
                // progress full flush.
                return perThread;
            }
            else
            {
                try
                {
                    // dwpt
                    if (!(fullFlush && fullFlushMarkDone == false))
                        throw new InvalidOperationException("found a stale DWPT but full flush mark phase is already done fullFlush: " + fullFlush + " markDone: " + fullFlushMarkDone);
                }
                finally
                {
                    perThread.Unlock();
                }
            }
        }

        throw new ObjectDisposedException("flush control is closed");
    }

    internal long MarkForFullFlush()
    {
        DocumentsWriterDeleteQueue flushingQueue;
        long seqNo;
        lock (this)
        {
            if (!(fullFlush == false))
                throw new InvalidOperationException("called DWFC#markForFullFlush() while full flush is still running");
            if (!(fullFlushMarkDone == false))
                throw new InvalidOperationException("full flush collection marker is still set to true");
            fullFlush = true;
            flushingQueue = documentsWriter.deleteQueue;
            // we do another full flush
            perThreadPool.LockNewWriters();
            // accounting might be off
            try
            {
                // if we have some sequence numbers that were never assigned:
                seqNo = documentsWriter.ResetDeleteQueue(perThreadPool.Count);
            }
            finally
            {
                perThreadPool.UnlockNewWriters();
            }
        }

        IList<DocumentsWriterPerThread> fullFlushBuffer = new List();
        foreach (DocumentsWriterPerThread next in perThreadPool.FilterAndLock(((dwpt) => dwpt.deleteQueue == flushingQueue)))
        {
            try
            {
                if (next.GetNumDocsInRAM() > 0)
                {
                    DocumentsWriterPerThread flushingDWPT;
                    lock (this)
                    {
                        if (next.IsFlushPending() == false)
                        {
                            SetFlushPending(next);
                        }

                        flushingDWPT = CheckOutForFlush(next);
                    }

                    if (!(flushingDWPT != null))
                        throw new InvalidOperationException("DWPT must never be null here since we hold the lock and it holds documents");
                    if (!(next == flushingDWPT))
                        throw new InvalidOperationException("flushControl returned different DWPT");
                    fullFlushBuffer.Add(flushingDWPT);
                }
                else
                {
                    // the pool and drop it on the floor.
                    bool checkout = perThreadPool.Checkout(next);
                    if (!(checkout))
                        throw new InvalidOperationException();
                }
            }
            finally
            {
                next.Unlock();
            }
        }

        lock (this)
        {
            /* make sure we move all DWPT that are where concurrently marked as
             * pending and moved to blocked are moved over to the flushQueue. There is
             * a chance that this happens since we marking DWPT for full flush without
             * blocking indexing.*/
            PruneBlockedQueue(flushingQueue);
            if (!(AssertBlockedFlushes(documentsWriter.deleteQueue)))
                throw new InvalidOperationException();
            flushQueue.AddAll(fullFlushBuffer);
            UpdateStallState();
            fullFlushMarkDone = true;
        }

        if (!(AssertActiveDeleteQueue(documentsWriter.deleteQueue)))
            throw new InvalidOperationException();
        if (!(flushingQueue.GetLastSequenceNumber() <= flushingQueue.GetMaxSeqNo()))
            throw new InvalidOperationException();
        return seqNo;
    }

    private bool AssertActiveDeleteQueue(DocumentsWriterDeleteQueue queue)
    {
        foreach (DocumentsWriterPerThread next in perThreadPool)
        {
            if (!(next.deleteQueue == queue))
                throw new InvalidOperationException("numDocs: " + next.GetNumDocsInRAM());
        }

        return true;
    }

    /// <summary>
    /// Prunes the blockedQueue by removing all DWPTs that are associated with the given flush queue.
    /// </summary>
    private void PruneBlockedQueue(DocumentsWriterDeleteQueue flushingQueue)
    {
        if (!(Thread.HoldsLock(this)))
            throw new InvalidOperationException();
        IEnumerator<DocumentsWriterPerThread> iterator = blockedFlushes.GetEnumerator();
        while (iterator.HasNext())
        {
            DocumentsWriterPerThread blockedFlush = iterator.Next();
            if (blockedFlush.deleteQueue == flushingQueue)
            {
                iterator.Remove();
                AddFlushingDWPT(blockedFlush);
                // don't decr pending here - it's already done when DWPT is blocked
                flushQueue.Add(blockedFlush);
            }
        }
    }

    internal void FinishFullFlush()
    {
        lock (this)
        {
            if (!(fullFlush))
                throw new InvalidOperationException();
            if (!(flushQueue.IsEmpty()))
                throw new InvalidOperationException();
            if (!(flushingWriters.IsEmpty()))
                throw new InvalidOperationException();
            try
            {
                if (!blockedFlushes.IsEmpty())
                {
                    if (!(AssertBlockedFlushes(documentsWriter.deleteQueue)))
                        throw new InvalidOperationException();
                    PruneBlockedQueue(documentsWriter.deleteQueue);
                    if (!(blockedFlushes.IsEmpty()))
                        throw new InvalidOperationException();
                }
            }
            finally
            {
                fullFlushMarkDone = fullFlush = false;
                UpdateStallState();
            }
        }
    }

    internal bool AssertBlockedFlushes(DocumentsWriterDeleteQueue flushingQueue)
    {
        foreach (DocumentsWriterPerThread blockedFlush in blockedFlushes)
        {
            if (!(blockedFlush.deleteQueue == flushingQueue))
                throw new InvalidOperationException();
        }

        return true;
    }

    internal void AbortFullFlushes()
    {
        lock (this)
        {
            try
            {
                AbortPendingFlushes();
            }
            finally
            {
                fullFlushMarkDone = fullFlush = false;
            }
        }
    }

    internal void AbortPendingFlushes()
    {
        lock (this)
        {
            try
            {
                foreach (DocumentsWriterPerThread dwpt in flushQueue)
                {
                    try
                    {
                        documentsWriter.SubtractFlushedNumDocs(dwpt.GetNumDocsInRAM());
                        dwpt.Abort();
                    }
                    catch (Exception ex)
                    {
                    }
                    finally
                    {
                        DoAfterFlush(dwpt);
                    }
                }

                foreach (DocumentsWriterPerThread blockedFlush in blockedFlushes)
                {
                    try
                    {
                        AddFlushingDWPT(blockedFlush);
                        documentsWriter.SubtractFlushedNumDocs(blockedFlush.GetNumDocsInRAM());
                        blockedFlush.Abort();
                    }
                    catch (Exception ex)
                    {
                    }
                    finally
                    {
                        DoAfterFlush(blockedFlush);
                    }
                }
            }
            finally
            {
                flushQueue.Clear();
                blockedFlushes.Clear();
                UpdateStallState();
            }
        }
    }

    /// <summary>
    /// Returns <code>true</code> if a full flush is currently running
    /// </summary>
    internal bool IsFullFlush()
    {
        lock (this)
        {
            return fullFlush;
        }
    }

    /// <summary>
    /// Returns the number of flushes that are already checked out but not yet actively flushing
    /// </summary>
    internal int NumQueuedFlushes()
    {
        lock (this)
        {
            return flushQueue.Count;
        }
    }

    /// <summary>
    /// Returns the number of flushes that are checked out but not yet available for flushing. This
    /// only applies during a full flush if a DWPT needs flushing but must not be flushed until the
    /// full flush has finished.
    /// </summary>
    internal int NumBlockedFlushes()
    {
        lock (this)
        {
            return blockedFlushes.Count;
        }
    }

    /// <summary>
    /// This method will block if too many DWPT are currently flushing and no checked out DWPT are
    /// available
    /// </summary>
    internal void WaitIfStalled()
    {
        stallControl.WaitIfStalled();
    }

    /// <summary>
    /// Returns <code>true</code> iff stalled
    /// </summary>
    internal bool AnyStalledThreads()
    {
        return stallControl.AnyStalledThreads();
    }

    /// <summary>
    /// Returns the {@link IndexWriter} {@link InfoStream}
    /// </summary>
    public InfoStream GetInfoStream()
    {
        return infoStream;
    }

    internal DocumentsWriterPerThread FindLargestNonPendingWriter()
    {
        lock (this)
        {
            DocumentsWriterPerThread maxRamUsingWriter = null;
            // been committed yet.
            long maxRamSoFar = -1;
            int count = 0;
            foreach (DocumentsWriterPerThread next in perThreadPool)
            {
                if (next.IsFlushPending() == false && next.GetNumDocsInRAM() > 0)
                {
                    long nextRam = next.GetLastCommittedBytesUsed();
                    if (infoStream.IsEnabled("FP"))
                    {
                        infoStream.Message("FP", "thread state has " + nextRam + " bytes; docInRAM=" + next.GetNumDocsInRAM());
                    }

                    count++;
                    if (nextRam > maxRamSoFar)
                    {
                        maxRamSoFar = nextRam;
                        maxRamUsingWriter = next;
                    }
                }
            }

            if (infoStream.IsEnabled("FP"))
            {
                infoStream.Message("FP", count + " in-use non-flushing threads states");
            }

            return maxRamUsingWriter;
        }
    }

    /// <summary>
    /// Returns the largest non-pending flushable DWPT or <code>null</code> if there is none.
    /// </summary>
    internal DocumentsWriterPerThread CheckoutLargestNonPendingWriter()
    {
        DocumentsWriterPerThread largestNonPendingWriter = FindLargestNonPendingWriter();
        if (largestNonPendingWriter != null)
        {
            // it's free queue
            largestNonPendingWriter.Lock();
            try
            {
                if (perThreadPool.IsRegistered(largestNonPendingWriter))
                {
                    lock (this)
                    {
                        try
                        {
                            return Checkout(largestNonPendingWriter, largestNonPendingWriter.IsFlushPending() == false);
                        }
                        finally
                        {
                            UpdateStallState();
                        }
                    }
                }
            }
            finally
            {
                largestNonPendingWriter.Unlock();
            }
        }

        return null;
    }

    internal long GetPeakActiveBytes()
    {
        return peakActiveBytes;
    }

    internal long GetPeakNetBytes()
    {
        return peakNetBytes;
    }
}