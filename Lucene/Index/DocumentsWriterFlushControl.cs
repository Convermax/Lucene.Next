using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// This class controls <see cref="DocumentsWriterPerThread"/> flushing during indexing. It tracks the
/// memory consumption per <see cref="DocumentsWriterPerThread"/> and uses a configured <see cref="FlushPolicy"/>
/// to decide if a <see cref="DocumentsWriterPerThread"/> must flush.
/// </para>
/// <para>
/// In addition to the <see cref="FlushPolicy"/> the flush control might set certain <see cref="DocumentsWriterPerThread"/> as flush pending iff a <see cref="DocumentsWriterPerThread"/> exceeds the
/// <see cref="IndexWriterConfig.RAMPerThreadHardLimitMB"/> to prevent address space exhaustion.
/// </para>
/// </summary>
internal sealed class DocumentsWriterFlushControl : IAccountable, IDisposable
{
    /// <summary>
    /// Hard limit on bytes of buffered deletes/updates held by the global delete queue. The underlying
    /// byte pools are addressed with 32-bit offsets, so they can never exceed 2048 MB.
    /// </summary>
    internal static readonly long DefaultMaxDeleteBytes = 1945L * 1024 * 1024;

    private readonly long hardMaxBytesPerDWPT;
    // visible for testing
    internal /*volatile*/ long maxDeleteBytes = DefaultMaxDeleteBytes;
    private long activeBytes = 0;
    private /*volatile*/ long flushBytes = 0;
    private volatile int numPending = 0;
    // only with assert
    private int numDocsSinceStalled = 0;
    private readonly AtomicBoolean flushDeletes = new AtomicBoolean(false);
    private bool fullFlush = false;
    // only for assertion that we don't get stale DWPTs from the pool
    private bool fullFlushMarkDone = false;
    // The flushQueue is used to concurrently distribute DWPTs that are ready to be flushed ie. when a
    // full flush is in
    // progress. This might be triggered by a commit or NRT refresh. The trigger will only walk all
    // eligible DWPTs and
    // mark them as flushable putting them in the flushQueue ready for other threads (ie. indexing
    // threads) to help flushing
    private readonly Queue<DocumentsWriterPerThread> flushQueue = new Queue<DocumentsWriterPerThread>();
    // only for safety reasons if a DWPT is close to the RAM limit
    private readonly Queue<DocumentsWriterPerThread> blockedFlushes = new Queue<DocumentsWriterPerThread>();
    // flushingWriters holds all currently flushing writers. There might be writers in this list that
    // are also in the flushQueue which means that writers in the flushingWriters list are not
    // necessarily
    // already actively flushing. They are only in the state of flushing and might be picked up in the
    // future by
    // polling the flushQueue
    private readonly HashSet<DocumentsWriterPerThread> flushingWriters = new HashSet<DocumentsWriterPerThread>();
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
        this.infoStream = config.InfoStream;
        this.perThreadPool = documentsWriter.perThreadPool;
        this.flushPolicy = config.FlushPolicy;
        this.config = config;
        this.hardMaxBytesPerDWPT = config.RAMPerThreadHardLimitMB * 1024L * 1024L;
        this.documentsWriter = documentsWriter;
    }

    public long ActiveBytes
    {
        get
        {
            lock (this)
            {
                return activeBytes;
            }
        }
    }

    internal long FlushingBytes => Interlocked.Read(ref flushBytes);

    internal long NetBytes()
    {
        lock (this)
        {
            return Interlocked.Read(ref flushBytes) + activeBytes;
        }
    }

    private long StallLimitBytes()
    {
        double maxRamMB = config.RAMBufferSizeMB;
        return maxRamMB != IndexWriterConfig.DisableAutoFlush ? (long)(2 * (maxRamMB * 1024 * 1024)) : long.MaxValue;
    }

    private bool AssertMemory()
    {
        double maxRamMB = config.RAMBufferSizeMB;
        // We can only assert if we have always been flushing by RAM usage; otherwise the assert will
        // false trip if e.g. the
        // flush-by-doc-count * doc size was large enough to use far more RAM than the sudden change to
        // IWC's maxRAMBufferSizeMB:
        if (maxRamMB != IndexWriterConfig.DisableAutoFlush && flushByRAMWasDisabled == false)
        {
            // for this assert we must be tolerant to ram buffer changes!
            maxConfiguredRamBuffer = Math.Max(maxRamMB, maxConfiguredRamBuffer);
            long ram = Interlocked.Read(ref flushBytes) + activeBytes;
            long ramBufferBytes = (long)(maxConfiguredRamBuffer * 1024 * 1024);
            // take peakDelta into account - worst case is that all flushing, pending and blocked DWPT had
            // maxMem and the last doc had the peakDelta
            // 2 * ramBufferBytes -> before we stall we need to cross the 2xRAM Buffer border this is
            // still a valid limit
            // (numPending + numFlushingDWPT() + numBlockedFlushes()) * peakDelta) -> those are the total
            // number of DWPT that are not active but not yet fully flushed
            // all of them could theoretically be taken out of the loop once they crossed the RAM buffer
            // and the last document was the peak delta
            // (numDocsSinceStalled * peakDelta) -> at any given time there could be n threads in flight
            // that crossed the stall control before we reached the limit and each of them could hold a
            // peak document
            long expected = (2 * ramBufferBytes) + ((numPending + NumFlushingDWPT() + NumBlockedFlushes()) * peakDelta) + (numDocsSinceStalled * peakDelta);
            // the expected ram consumption is an upper bound at this point and not really the expected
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
                if (Asserts.Enabled && !(ram <= expected))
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
        peakFlushBytes = Math.Max(peakFlushBytes, Interlocked.Read(ref flushBytes));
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
        double ramBufferSizeMB = config.RAMBufferSizeMB;
        if (ramBufferSizeMB == IndexWriterConfig.DisableAutoFlush)
        {
            ramBufferSizeMB = config.RAMPerThreadHardLimitMB;
        }

        // No more than ~0.1% of the RAM buffer size.
        long granularity = (long)(ramBufferSizeMB * 1024.0D);
        // Or 16kB, so that with e.g. 64 active DWPTs, we'd never be missing more than 64*16kB = 1MB in
        // the global RAM buffer accounting.
        granularity = Math.Min(granularity, 16 * 1024L);
        return granularity;
    }

    internal DocumentsWriterPerThread DoAfterDocument(DocumentsWriterPerThread perThread)
    {
        long delta = perThread.CommitLastBytesUsedDelta;
        // in order to prevent contention in the case of many threads indexing small documents
        // we skip ram accounting unless the DWPT accumulated enough ram to be worthwhile
        if (config.MaxBufferedDocs == IndexWriterConfig.DisableAutoFlush && delta < RamBufferGranularity())
        {
            // Skip accounting for now, we'll come back to it later when the delta is bigger
            return null;
        }

        lock (this)
        {
            // we need to commit this under lock but calculate it outside of the lock to minimize the time
            // this lock is held
            // per document. The reason we update this under lock is that we mark DWPTs as pending without
            // acquiring its
            // lock in #setFlushPending and this also reads the committed bytes and modifies the
            // flush/activeBytes.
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
                    Interlocked.Add(ref flushBytes, delta);
                    if (Asserts.Enabled && !UpdatePeaks(delta))
                        throw new InvalidOperationException("UpdatePeaks(delta)");
                }
                else
                {
                    activeBytes += delta;
                    if (Asserts.Enabled && !UpdatePeaks(delta))
                        throw new InvalidOperationException("UpdatePeaks(delta)");
                    flushPolicy.OnChange(this, perThread);
                    if (!perThread.IsFlushPending() && perThread.RamBytesUsed > hardMaxBytesPerDWPT)
                    {
                        // Safety check to prevent a single DWPT exceeding its RAM limit. This
                        // is super important since we can not address more than 2048 MB per DWPT
                        SetFlushPending(perThread);
                    }
                }

                return Checkout(perThread, false);
            }
            finally
            {
                bool stalled = UpdateStallState();
                if (Asserts.Enabled && !(AssertNumDocsSinceStalled(stalled) && AssertMemory()))
                    throw new InvalidOperationException("AssertNumDocsSinceStalled(stalled)&&AssertMemory()");
            }
        }
    }

    private DocumentsWriterPerThread Checkout(DocumentsWriterPerThread perThread, bool markPending)
    {
        if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
            throw new InvalidOperationException("Thread.HoldsLock(this)");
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
                if (Asserts.Enabled && !(perThread.IsFlushPending() == false))
                    throw new InvalidOperationException("perThread.IsFlushPending()==false");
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
            if (Asserts.Enabled && !flushingWriters.Contains(dwpt))
                throw new InvalidOperationException("flushingWriters.Contains(dwpt)");
            try
            {
                flushingWriters.Remove(dwpt);
                Interlocked.Add(ref flushBytes, -dwpt.LastCommittedBytesUsed);
                if (Asserts.Enabled && !AssertMemory())
                    throw new InvalidOperationException("AssertMemory()");
            }
            finally
            {
                try
                {
                    UpdateStallState();
                }
                finally
                {
                    this.NotifyAll();
                }
            }
        }
    }

    private long stallStartNS;
    private bool UpdateStallState()
    {
        if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
            throw new InvalidOperationException("Thread.HoldsLock(this)");
        long limit = StallLimitBytes();
        /*
         * we block indexing threads if net byte grows due to slow flushes
         * yet, for small ram buffers and large documents we can easily
         * reach the limit without any ongoing flushes. we need to ensure
         * that we don't stall/block if an ongoing or pending flush can
         * not free up enough memory to release the stall lock.
         */
        bool stall = (activeBytes + Interlocked.Read(ref flushBytes)) > limit && activeBytes < limit && !closed;
        // Deletes cannot be applied during a full flush, so if the buffer fed by the new delete queue
        // reaches its hard limit we must block indexing until the full flush completes.
        stall |= fullFlush && !closed && DeleteBytesUsed >= Volatile.Read(ref maxDeleteBytes);
        if (infoStream.IsEnabled("DWFC"))
        {
            if (stall != stallControl.AnyStalledThreads())
            {
                if (stall)
                {
                    infoStream.Message("DW", String.Format(Locale.Root, "now stalling flushes: netBytes: {0:F1} MB flushBytes: {1:F1} MB fullFlush: {2}", NetBytes() / 1024.0 / 1024.0, FlushingBytes / 1024.0 / 1024.0, fullFlush ? "true" : "false"));
                    stallStartNS = JavaSystem.NanoTime();
                }
                else
                {
                    infoStream.Message("DW", String.Format(Locale.Root, "done stalling flushes for {0:F1} msec: netBytes: {1:F1} MB flushBytes: {2:F1} MB fullFlush: {3}", (JavaSystem.NanoTime() - stallStartNS) / (double)TimeUnit.Milliseconds.ToNanos(1), NetBytes() / 1024.0 / 1024.0, FlushingBytes / 1024.0 / 1024.0, fullFlush ? "true" : "false"));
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
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new Util.ThreadInterruptedException(e);
                }
            }
        }
    }

    /// <summary>
    /// Sets flush pending state on the given <see cref="DocumentsWriterPerThread"/>. The <see cref="DocumentsWriterPerThread"/> must have indexed at least on Document and must not be already
    /// pending.
    /// </summary>
    public void SetFlushPending(DocumentsWriterPerThread perThread)
    {
        lock (this)
        {
            if (Asserts.Enabled && !(!perThread.IsFlushPending()))
                throw new InvalidOperationException("!perThread.IsFlushPending()");
            if (perThread.NumDocsInRAM > 0)
            {
                // write access synced
                perThread.SetFlushPending();
                long bytes = perThread.LastCommittedBytesUsed;
                Interlocked.Add(ref flushBytes, bytes);
                activeBytes -= bytes;
                // write access synced
                numPending++;
                if (Asserts.Enabled && !AssertMemory())
                    throw new InvalidOperationException("AssertMemory()");
            } // don't assert on numDocs since we could hit an abort excp. while selecting that dwpt for
              // flushing
        }
    }

    internal void DoOnAbort(DocumentsWriterPerThread perThread)
    {
        lock (this)
        {
            try
            {
                if (Asserts.Enabled && !perThreadPool.IsRegistered(perThread))
                    throw new InvalidOperationException("perThreadPool.IsRegistered(perThread)");
                if (Asserts.Enabled && !perThread.IsHeldByCurrentThread)
                    throw new InvalidOperationException("perThread.IsHeldByCurrentThread()");
                if (perThread.IsFlushPending())
                {
                    Interlocked.Add(ref flushBytes, -perThread.LastCommittedBytesUsed);
                }
                else
                {
                    activeBytes -= perThread.LastCommittedBytesUsed;
                }

                if (Asserts.Enabled && !AssertMemory())
                    throw new InvalidOperationException("AssertMemory()"); // Take it out of the loop this DWPT is stale
            }
            finally
            {
                UpdateStallState();
                bool checkedOut = perThreadPool.Checkout(perThread);
                if (Asserts.Enabled && !checkedOut)
                    throw new InvalidOperationException("checkedOut");
            }
        }
    }

    /// <summary>
    /// To be called only by the owner of this object's monitor lock
    /// </summary>
    private void CheckoutAndBlock(DocumentsWriterPerThread perThread)
    {
        if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
            throw new InvalidOperationException("Thread.HoldsLock(this)");
        if (Asserts.Enabled && !perThreadPool.IsRegistered(perThread))
            throw new InvalidOperationException("perThreadPool.IsRegistered(perThread)");
        if (Asserts.Enabled && !perThread.IsHeldByCurrentThread)
            throw new InvalidOperationException("perThread.IsHeldByCurrentThread()");
        if (Asserts.Enabled && !perThread.IsFlushPending())
            throw new InvalidOperationException("can not block non-pending threadstate");
        if (Asserts.Enabled && !fullFlush)
            throw new InvalidOperationException("can not block if fullFlush == false");
        // write access synced
        numPending--;
        blockedFlushes.Add(perThread);
        bool checkedOut = perThreadPool.Checkout(perThread);
        if (Asserts.Enabled && !checkedOut)
            throw new InvalidOperationException("checkedOut");
    }

    private DocumentsWriterPerThread CheckOutForFlush(DocumentsWriterPerThread perThread)
    {
        lock (this)
        {
            if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
                throw new InvalidOperationException("Thread.HoldsLock(this)");
            if (Asserts.Enabled && !perThread.IsFlushPending())
                throw new InvalidOperationException("perThread.IsFlushPending()");
            if (Asserts.Enabled && !perThread.IsHeldByCurrentThread)
                throw new InvalidOperationException("perThread.IsHeldByCurrentThread()");
            if (Asserts.Enabled && !perThreadPool.IsRegistered(perThread))
                throw new InvalidOperationException("perThreadPool.IsRegistered(perThread)");
            try
            {
                AddFlushingDWPT(perThread);
                // write access synced
                numPending--;
                bool checkedOut = perThreadPool.Checkout(perThread);
                if (Asserts.Enabled && !checkedOut)
                    throw new InvalidOperationException("checkedOut");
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
        if (Asserts.Enabled && !(flushingWriters.Contains(perThread) == false))
            throw new InvalidOperationException("DWPT is already flushing");
        // Record the flushing DWPT to reduce flushBytes in doAfterFlush
        flushingWriters.Add(perThread);
    }

    public override string ToString()
    {
        return "DocumentsWriterFlushControl [activeBytes=" + activeBytes + ", flushBytes=" + Interlocked.Read(ref flushBytes) + "]";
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
                            // Ahead of Java: a full flush may have begun since the lock was given back. A writer that belongs to the time after it must not be
                            // flushed before it is over
                            lock (this)
                            {
                                if (this.fullFlush == false && perThreadPool.IsRegistered(next))
                                {
                                    return CheckOutForFlush(next);
                                }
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
            // set by DW to signal that we are closing. in this case we try to not stall any threads anymore
            // etc.
            closed = true;
        }
    }

    /// <summary>
    /// Returns an iterator that provides access to all currently active <see cref="DocumentsWriterPerThread"/>s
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
            UpdateStallState();
        }
    }

    /// <summary>
    /// Returns heap bytes currently consumed by buffered deletes/updates that would be freed if we
    /// pushed all deletes. This does not include bytes consumed by already pushed delete/update
    /// packets.
    /// </summary>
    public long DeleteBytesUsed => documentsWriter.deleteQueue.RamBytesUsed;

    public long RamBytesUsed
    {
        get
        {
            // TODO: improve this to return more detailed info?
            return DeleteBytesUsed + NetBytes();
        }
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
    /// <see cref="GetAndResetApplyAllDeletes()"/> to make sure that a single thread applies deletes.
    /// </summary>
    public bool ApplyAllDeletes => flushDeletes.Get();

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
                // simply return the DWPT even in a flush all case since we already hold the lock and the
                // DWPT is not stale
                // since it has the current delete queue associated with it. This means we have established
                // a happens-before
                // relationship and all docs indexed into this DWPT are guaranteed to not be flushed with
                // the currently
                // progress full flush.
                return perThread;
            }
            else
            {
                try
                {
                    // we must first assert otherwise the full flush might make progress once we unlock the
                    // dwpt
                    if (Asserts.Enabled && !(fullFlush && fullFlushMarkDone == false))
                        throw new InvalidOperationException("found a stale DWPT but full flush mark phase is already done fullFlush: " + fullFlush + " markDone: " + fullFlushMarkDone);
                }
                finally
                {
                    perThread.Unlock(); // There is a flush-all in process and this DWPT is
                                        // now stale - try another one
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
            if (Asserts.Enabled && !(fullFlush == false))
                throw new InvalidOperationException("called DWFC#markForFullFlush() while full flush is still running");
            if (Asserts.Enabled && !(fullFlushMarkDone == false))
                throw new InvalidOperationException("full flush collection marker is still set to true");
            fullFlush = true;
            flushingQueue = documentsWriter.deleteQueue;
            // Set a new delete queue - all subsequent DWPT will use this queue until
            // we do another full flush
            perThreadPool.LockNewWriters(); // no new thread-states while we do a flush otherwise the seqNo
            // accounting might be off
            try
            {
                // Insert a gap in seqNo of current active thread count, in the worst case each of those
                // threads now have one operation in flight.  It's fine
                // if we have some sequence numbers that were never assigned:
                seqNo = documentsWriter.ResetDeleteQueue(perThreadPool.Count);
            }
            finally
            {
                perThreadPool.UnlockNewWriters();
            }
        }

        IList<DocumentsWriterPerThread> fullFlushBuffer = new List<DocumentsWriterPerThread>();
        foreach (DocumentsWriterPerThread next in perThreadPool.FilterAndLock((dwpt) => dwpt.deleteQueue == flushingQueue))
        {
            try
            {
                if (next.NumDocsInRAM > 0)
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

                    if (Asserts.Enabled && !(flushingDWPT != null))
                        throw new InvalidOperationException("DWPT must never be null here since we hold the lock and it holds documents");
                    if (Asserts.Enabled && !(next == flushingDWPT))
                        throw new InvalidOperationException("flushControl returned different DWPT");
                    fullFlushBuffer.Add(flushingDWPT);
                }
                else
                {
                    // it's possible that we get a DWPT with 0 docs if we flush concurrently to
                    // threads getting DWPTs from the pool. In this case we simply remove it from
                    // the pool and drop it on the floor.
                    bool checkout = perThreadPool.Checkout(next);
                    if (Asserts.Enabled && !checkout)
                        throw new InvalidOperationException("checkout");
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
            if (Asserts.Enabled && !AssertBlockedFlushes(documentsWriter.deleteQueue))
                throw new InvalidOperationException("AssertBlockedFlushes(documentsWriter.deleteQueue)");
            flushQueue.AddAll(fullFlushBuffer);
            UpdateStallState();
            fullFlushMarkDone = true; // at this point we must have collected all DWPTs that belong to the old delete
                                      // queue
        }

        if (Asserts.Enabled && !AssertActiveDeleteQueue(documentsWriter.deleteQueue))
            throw new InvalidOperationException("AssertActiveDeleteQueue(documentsWriter.deleteQueue)");
        if (Asserts.Enabled && !(flushingQueue.LastSequenceNumber <= flushingQueue.MaxSeqNo))
            throw new InvalidOperationException("flushingQueue.GetLastSequenceNumber()<=flushingQueue.GetMaxSeqNo()");
        return seqNo;
    }

    private bool AssertActiveDeleteQueue(DocumentsWriterDeleteQueue queue)
    {
        foreach (DocumentsWriterPerThread next in perThreadPool)
        {
            if (Asserts.Enabled && !(next.deleteQueue == queue))
                throw new InvalidOperationException("numDocs: " + next.NumDocsInRAM);
        }

        return true;
    }

    /// <summary>
    /// Prunes the blockedQueue by removing all DWPTs that are associated with the given flush queue.
    /// </summary>
    private void PruneBlockedQueue(DocumentsWriterDeleteQueue flushingQueue)
    {
        if (Asserts.Enabled && !ThreadingUtils.HoldsLock(this))
            throw new InvalidOperationException("Thread.HoldsLock(this)");
        for (int remaining = blockedFlushes.Count; remaining > 0; remaining--)
        {
            DocumentsWriterPerThread blockedFlush = blockedFlushes.Dequeue();
            if (blockedFlush.deleteQueue == flushingQueue)
            {
                AddFlushingDWPT(blockedFlush);
                // don't decr pending here - it's already done when DWPT is blocked
                flushQueue.Add(blockedFlush);
            }
            else
            {
                blockedFlushes.Enqueue(blockedFlush);
            }
        }
    }

    internal void FinishFullFlush()
    {
        lock (this)
        {
            if (Asserts.Enabled && !fullFlush)
                throw new InvalidOperationException("fullFlush");
            if (Asserts.Enabled && !flushQueue.IsEmpty())
                throw new InvalidOperationException("flushQueue.IsEmpty()");
            if (Asserts.Enabled && !flushingWriters.IsEmpty())
                throw new InvalidOperationException("flushingWriters.IsEmpty()");
            try
            {
                if (!blockedFlushes.IsEmpty())
                {
                    if (Asserts.Enabled && !AssertBlockedFlushes(documentsWriter.deleteQueue))
                        throw new InvalidOperationException("AssertBlockedFlushes(documentsWriter.deleteQueue)");
                    PruneBlockedQueue(documentsWriter.deleteQueue);
                    if (Asserts.Enabled && !blockedFlushes.IsEmpty())
                        throw new InvalidOperationException("blockedFlushes.IsEmpty()");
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
            if (Asserts.Enabled && !(blockedFlush.deleteQueue == flushingQueue))
                throw new InvalidOperationException("blockedFlush.deleteQueue==flushingQueue");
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
                UpdateStallState();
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
                        documentsWriter.SubtractFlushedNumDocs(dwpt.NumDocsInRAM);
                        dwpt.Abort();
                    }
                    catch (Exception)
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
                        AddFlushingDWPT(blockedFlush); // add the blockedFlushes for correct accounting in doAfterFlush
                        documentsWriter.SubtractFlushedNumDocs(blockedFlush.NumDocsInRAM);
                        blockedFlush.Abort();
                    }
                    catch (Exception)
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
    /// Returns <c>true</c> if a full flush is currently running
    /// </summary>
    internal bool IsFullFlush
    {
        get
        {
            lock (this)
            {
                return fullFlush;
            }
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
    /// Returns <c>true</c> iff stalled
    /// </summary>
    internal bool AnyStalledThreads()
    {
        return stallControl.AnyStalledThreads();
    }

    /// <summary>
    /// Returns the <see cref="IndexWriter"/> <see cref="InfoStream"/>
    /// </summary>
    public InfoStream InfoStream => infoStream;

    internal DocumentsWriterPerThread FindLargestNonPendingWriter()
    {
        lock (this)
        {
            DocumentsWriterPerThread maxRamUsingWriter = null;
            // Note: should be initialized to -1 since some DWPTs might return 0 if their RAM usage has not
            // been committed yet.
            long maxRamSoFar = -1;
            int count = 0;
            foreach (DocumentsWriterPerThread next in perThreadPool)
            {
                if (next.IsFlushPending() == false && next.NumDocsInRAM > 0)
                {
                    long nextRam = next.LastCommittedBytesUsed;
                    if (infoStream.IsEnabled("FP"))
                    {
                        infoStream.Message("FP", "thread state has " + nextRam + " bytes; docInRAM=" + next.NumDocsInRAM);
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
    /// Returns the largest non-pending flushable DWPT or <c>null</c> if there is none.
    /// </summary>
    internal DocumentsWriterPerThread CheckoutLargestNonPendingWriter()
    {
        DocumentsWriterPerThread largestNonPendingWriter = FindLargestNonPendingWriter();
        if (largestNonPendingWriter != null)
        {
            // we only lock this very briefly to swap it's DWPT out - we don't go through the DWPTPool and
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

    internal long PeakActiveBytes => peakActiveBytes;

    internal long PeakNetBytes => peakNetBytes;
}
