using Lucene.Internal.Hppc;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Tracks the stream of <see cref="FrozenBufferedUpdates"/>. When DocumentsWriterPerThread flushes, its
/// buffered deletes and updates are appended to this stream and immediately resolved (to actual
/// docIDs, per segment) using the indexing thread that triggered the flush for concurrency. When a
/// merge kicks off, we sync to ensure all resolving packets complete. We also apply to all segments
/// when NRT reader is pulled, commit/close is called, or when too many deletes or updates are
/// buffered and must be flushed (by RAM usage or by count).
/// </para>
/// <para>
/// Each packet is assigned a generation, and each flushed or merged segment is also assigned a
/// generation, so we can track which BufferedDeletes packets to apply to any given segment.
/// </para>
/// </summary>
internal sealed class BufferedUpdatesStream : IAccountable
{
    private readonly HashSet<FrozenBufferedUpdates> updates = new HashSet<FrozenBufferedUpdates>();
    // Starts at 1 so that SegmentInfos that have never had
    // deletes applied (whose bufferedDelGen defaults to 0)
    // will be correct:
    private long nextGen = 1;
    private readonly FinishedSegments finishedSegments;
    private readonly InfoStream infoStream;
    private readonly AtomicInt64 bytesUsed = new AtomicInt64();
    internal BufferedUpdatesStream(InfoStream infoStream)
    {
        this.infoStream = infoStream;
        this.finishedSegments = new FinishedSegments(infoStream);
    }

    // Appends a new packet of buffered deletes to the stream,
    // setting its generation:
    internal long Push(FrozenBufferedUpdates packet)
    {
        lock (this)
        {
            /*
             * The insert operation must be atomic. If we let threads increment the gen
             * and push the packet afterwards we risk that packets are out of order.
             * With DWPT this is possible if two or more flushes are racing for pushing
             * updates. If the pushed packets get our of order would loose documents
             * since deletes are applied to the wrong segments.
             */
            packet.SetDelGen(nextGen++);
            if (Asserts.Enabled && !packet.Any())
                throw new InvalidOperationException("packet.Any()");
            if (Asserts.Enabled && !CheckDeleteStats())
                throw new InvalidOperationException("CheckDeleteStats()");
            updates.Add(packet);
            bytesUsed.AddAndGet(packet.bytesUsed);
            if (infoStream.IsEnabled("BD"))
            {
                infoStream.Message("BD", String.Format(Locale.Root, "push new packet ({0}), packetCount={1}, bytesUsed={2:F3} MB", packet, updates.Count, bytesUsed.Get() / 1024.0 / 1024.0));
            }

            if (Asserts.Enabled && !CheckDeleteStats())
                throw new InvalidOperationException("CheckDeleteStats()");
            return packet.DelGen();
        }
    }

    internal int PendingUpdatesCount
    {
        get
        {
            lock (this)
            {
                return updates.Count;
            }
        }
    }

    /// <summary>
    /// Only used by IW.rollback
    /// </summary>
    internal void Clear()
    {
        lock (this)
        {
            updates.Clear();
            nextGen = 1;
            finishedSegments.Clear();
            bytesUsed.Set(0);
        }
    }

    internal bool Any()
    {
        return bytesUsed.Get() != 0;
    }

    public long RamBytesUsed => bytesUsed.Get();

    /// <summary>
    /// </summary>
    /// <param name = "AnyDeletes">True if any actual deletes took place:</param>
    /// <param name = "AllDeleted">If non-null, contains segments that are 100% deleted</param>
    internal record ApplyDeletesResult(bool AnyDeletes, IList<SegmentCommitInfo> AllDeleted)
    {
    }

    /// <summary>
    /// Waits for all in-flight packets, which are already being resolved concurrently by indexing
    /// threads, to finish. Returns true if there were any new deletes or updates. This is called for
    /// refresh, commit.
    /// </summary>
    internal void WaitApplyAll(IndexWriter writer)
    {
        if (Asserts.Enabled && !(ThreadingUtils.HoldsLock(writer) == false))
            throw new InvalidOperationException("Thread.HoldsLock(writer)==false");
        HashSet<FrozenBufferedUpdates> waitFor;
        lock (this)
        {
            waitFor = new HashSet<FrozenBufferedUpdates>(updates);
        }

        WaitApply(waitFor, writer);
    }

    /// <summary>
    /// Returns true if this delGen is still running.
    /// </summary>
    internal bool StillRunning(long delGen)
    {
        return finishedSegments.StillRunning(delGen);
    }

    internal void FinishedSegment(long delGen)
    {
        finishedSegments.FinishedSegment(delGen);
    }

    /// <summary>
    /// Called by indexing threads once they are fully done resolving all deletes for the provided
    /// delGen. We track the completed delGens and record the maximum delGen for which all prior
    /// delGens, inclusive, are completed, so that it's safe for doc values updates to apply and write.
    /// </summary>
    internal void Finished(FrozenBufferedUpdates packet)
    {
        lock (this)
        {
            // TODO: would be a bit more memory efficient to track this per-segment, so when each segment
            // writes it writes all packets finished for
            // it, rather than only recording here, across all segments.  But, more complex code, and more
            // CPU, and maybe not so much impact in
            // practice?
            if (Asserts.Enabled && !(packet.Applied.Count == 1))
                throw new InvalidOperationException("packet=" + packet);
            packet.Applied.CountDown();
            updates.Remove(packet);
            bytesUsed.AddAndGet(-packet.bytesUsed);
            FinishedSegment(packet.DelGen());
        }
    }

    /// <summary>
    /// All frozen packets up to and including this del gen are guaranteed to be finished.
    /// </summary>
    internal long CompletedDelGen => finishedSegments.CompletedDelGen;

    /// <summary>
    /// Waits only for those in-flight packets that apply to these merge segments. This is called when
    /// a merge needs to finish and must ensure all deletes to the merging segments are resolved.
    /// </summary>
    internal void WaitApplyForMerge(IList<SegmentCommitInfo> mergeInfos, IndexWriter writer)
    {
        long maxDelGen = long.MinValue;
        foreach (SegmentCommitInfo info in mergeInfos)
        {
            maxDelGen = Math.Max(maxDelGen, info.BufferedDeletesGen);
        }

        HashSet<FrozenBufferedUpdates> waitFor = new HashSet<FrozenBufferedUpdates>();
        lock (this)
        {
            foreach (FrozenBufferedUpdates packet in updates)
            {
                if (packet.DelGen() <= maxDelGen)
                {
                    // We must wait for this packet before finishing the merge because its
                    // deletes apply to a subset of the segments being merged:
                    waitFor.Add(packet);
                }
            }
        }

        if (infoStream.IsEnabled("BD"))
        {
            infoStream.Message("BD", "waitApplyForMerge: " + waitFor.Count + " packets, " + mergeInfos.Count + " merging segments");
        }

        WaitApply(waitFor, writer);
    }

    private void WaitApply(HashSet<FrozenBufferedUpdates> waitFor, IndexWriter writer)
    {
        long startNS = JavaSystem.NanoTime();
        int packetCount = waitFor.Count;
        if (waitFor.IsEmpty())
        {
            if (infoStream.IsEnabled("BD"))
            {
                infoStream.Message("BD", "waitApply: no deletes to apply");
            }

            return;
        }

        if (infoStream.IsEnabled("BD"))
        {
            infoStream.Message("BD", "waitApply: " + waitFor.Count + " packets: " + JavaText.Format(waitFor));
        }

        List<FrozenBufferedUpdates> pendingPackets = new List<FrozenBufferedUpdates>();
        long totalDelCount = 0;
        foreach (FrozenBufferedUpdates packet in waitFor)
        {
            // Frozen packets are now resolved, concurrently, by the indexing threads that
            // create them, by adding a DocumentsWriter.ResolveUpdatesEvent to the events queue,
            // but if we get here and the packet is not yet resolved, we resolve it now ourselves:
            if (writer.TryApply(packet) == false)
            {
                // if somebody else is currently applying it - move on to the next one and force apply below
                pendingPackets.Add(packet);
            }

            totalDelCount += packet.TotalDelCount;
        }

        foreach (FrozenBufferedUpdates packet in pendingPackets)
        {
            // now block on all the packets that were concurrently applied to ensure they are due before
            // we continue.
            writer.ForceApply(packet);
        }

        if (infoStream.IsEnabled("BD"))
        {
            infoStream.Message("BD", String.Format(Locale.Root, "waitApply: done {0} packets; totalDelCount={1}; totBytesUsed={2}; took {3:F2} msec", packetCount, totalDelCount, bytesUsed.Get(), (JavaSystem.NanoTime() - startNS) / (double)TimeUnit.Milliseconds.ToNanos(1)));
        }
    }

    internal long GetNextGen()
    {
        lock (this)
        {
            return nextGen++;
        }
    }

    /// <summary>
    /// Holds all per-segment internal state used while resolving deletions.
    /// </summary>
    internal sealed class SegmentState : IDisposable
    {
        internal readonly long delGen;
        internal readonly ReadersAndUpdates rld;
        internal readonly SegmentReader reader;
        internal readonly int startDelCount;
        private readonly IOConsumer<ReadersAndUpdates> onClose;
        internal TermsEnum termsEnum;
        internal PostingsEnum postingsEnum;
        internal BytesRef term;
        internal SegmentState(ReadersAndUpdates rld, IOConsumer<ReadersAndUpdates> onClose, SegmentCommitInfo info)
        {
            this.rld = rld;
            reader = rld.GetReader(IOContext.Default);
            startDelCount = rld.DelCount;
            delGen = info.BufferedDeletesGen;
            this.onClose = onClose;
        }

        public override string ToString()
        {
            return "SegmentState(" + rld.info + ")";
        }

        public void Dispose()
        {
            IOUtils.Dispose(WrapperUtils.Create(() => rld.Release(reader)), WrapperUtils.Create(() => onClose(rld)));
        }
    }

    // only for assert
    private bool CheckDeleteStats()
    {
        long bytesUsed2 = 0;
        foreach (FrozenBufferedUpdates packet in updates)
        {
            bytesUsed2 += packet.bytesUsed;
        }

        if (Asserts.Enabled && !(bytesUsed2 == bytesUsed.Get()))
            throw new InvalidOperationException("bytesUsed2=" + bytesUsed2 + " vs " + bytesUsed);
        return true;
    }

    /// <summary>
    /// Tracks the contiguous range of packets that have finished resolving. We need this because the
    /// packets are concurrently resolved, and we can only write to disk the contiguous completed
    /// packets.
    /// </summary>
    private class FinishedSegments
    {
        /// <summary>
        /// Largest del gen, inclusive, for which all prior packets have finished applying.
        /// </summary>
        private long completedDelGen;
        /// <summary>
        /// This lets us track the "holes" in the current frontier of applying del gens; once the holes
        /// are filled in we can advance completedDelGen.
        /// </summary>
        private readonly LongHashSet finishedDelGens = new LongHashSet();
        private readonly InfoStream infoStream;
        internal FinishedSegments(InfoStream infoStream)
        {
            this.infoStream = infoStream;
        }

        internal virtual void Clear()
        {
            lock (this)
            {
                finishedDelGens.Clear();
                completedDelGen = 0;
            }
        }

        internal virtual bool StillRunning(long delGen)
        {
            lock (this)
            {
                return delGen > completedDelGen && finishedDelGens.Contains(delGen) == false;
            }
        }

        internal virtual long CompletedDelGen
        {
            get
            {
                lock (this)
                {
                    return completedDelGen;
                }
            }
        }

        internal virtual void FinishedSegment(long delGen)
        {
            lock (this)
            {
                finishedDelGens.Add(delGen);
                while (true)
                {
                    if (finishedDelGens.Contains(completedDelGen + 1))
                    {
                        finishedDelGens.Remove(completedDelGen + 1);
                        completedDelGen++;
                    }
                    else
                    {
                        break;
                    }
                }

                if (infoStream.IsEnabled("BD"))
                {
                    infoStream.Message("BD", "finished packet delGen=" + delGen + " now completedDelGen=" + completedDelGen);
                }
            }
        }
    }
}
