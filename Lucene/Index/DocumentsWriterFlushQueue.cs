using static Lucene.Index.DocumentsWriterPerThread;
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

namespace Lucene.Index;
internal sealed class DocumentsWriterFlushQueue
{
    private readonly Queue<FlushTicket> queue = new Queue<FlushTicket>();
    // we track tickets separately since count must be present even before the ticket is
    // constructed ie. queue.size would not reflect it.
    private readonly AtomicInt32 ticketCount = new AtomicInt32();
    private readonly System.Threading.Lock purgeLock = new System.Threading.Lock();
    internal FlushTicket AddTicket(Func<FlushTicket> ticketSupplier)
    {
        lock (this)
        {
            // first inc the ticket count - freeze opens a window for #anyChanges to fail
            IncTickets();
            try
            {
                FlushTicket ticket = ticketSupplier.Get();
                if (ticket != null)
                {
                    // no need to publish anything if we don't have any frozen updates
                    queue.Add(ticket);
                }

                return ticket;
            }
            catch (Exception t)
            {
                DecTickets();
                throw;
            }
        }
    }

    private void IncTickets()
    {
        int numTickets = ticketCount.IncrementAndGet();
        if (Asserts.Enabled && !(numTickets > 0))
            throw new InvalidOperationException("numTickets>0");
    }

    private void DecTickets()
    {
        int numTickets = ticketCount.DecrementAndGet();
        if (Asserts.Enabled && !(numTickets >= 0))
            throw new InvalidOperationException("numTickets>=0");
    }

    internal void AddSegment(FlushTicket ticket, Lucene.Index.DocumentsWriterPerThread.FlushedSegment segment)
    {
        lock (this)
        {
            if (Asserts.Enabled && !(ticket.hasSegment))
                throw new InvalidOperationException("ticket.hasSegment");
            // the actual flush is done asynchronously and once done the FlushedSegment
            // is passed to the flush ticket
            ticket.SetSegment(segment);
        }
    }

    internal void MarkTicketFailed(FlushTicket ticket)
    {
        lock (this)
        {
            if (Asserts.Enabled && !(ticket.hasSegment))
                throw new InvalidOperationException("ticket.hasSegment");
            // to free the queue we mark tickets as failed just to clean up the queue.
            ticket.SetFailed();
        }
    }

    internal bool HasTickets()
    {
        if (Asserts.Enabled && !(ticketCount.Get() >= 0))
            throw new InvalidOperationException("ticketCount should be >= 0 but was: " + ticketCount.Get());
        return ticketCount.Get() != 0;
    }

    private void InnerPurge(IOConsumer<FlushTicket> consumer)
    {
        if (Asserts.Enabled && !(purgeLock.IsHeldByCurrentThread()))
            throw new InvalidOperationException("purgeLock.IsHeldByCurrentThread()");
        while (true)
        {
            FlushTicket? head;
            bool canPublish;
            lock (this)
            {
                var result = queue.TryPeek(out head);
                // do this synced
                canPublish = result && head.CanPublish();
            }

            if (canPublish)
            {
                try
                {
                    /*
                     * if we block on publish -> lock IW -> lock BufferedDeletes we don't block
                     * concurrent segment flushes just because they want to append to the queue.
                     * the downside is that we need to force a purge on fullFlush since there could
                     * be a ticket still in the queue.
                     */
                    consumer(head);
                }
                finally
                {
                    lock (this)
                    {
                        // finally remove the published ticket from the queue
                        FlushTicket poll = queue.Poll();
                        DecTickets();
                        // we hold the purgeLock so no other thread should have polled:
                        if (Asserts.Enabled && !(poll == head))
                            throw new InvalidOperationException("poll==head");
                    }
                }
            }
            else
            {
                break;
            }
        }
    }

    internal void ForcePurge(IOConsumer<FlushTicket> consumer)
    {
        if (Asserts.Enabled && !(!ThreadingUtils.HoldsLock(this)))
            throw new InvalidOperationException("!Thread.HoldsLock(this)");
        purgeLock.Lock();
        try
        {
            InnerPurge(consumer);
        }
        finally
        {
            purgeLock.Unlock();
        }
    }

    internal void TryPurge(IOConsumer<FlushTicket> consumer)
    {
        if (Asserts.Enabled && !(!ThreadingUtils.HoldsLock(this)))
            throw new InvalidOperationException("!Thread.HoldsLock(this)");
        if (purgeLock.TryLock())
        {
            try
            {
                InnerPurge(consumer);
            }
            finally
            {
                purgeLock.Unlock();
            }
        }
    }

    internal int GetTicketCount()
    {
        return ticketCount.Get();
    }

    internal sealed class FlushTicket
    {
        private readonly FrozenBufferedUpdates frozenUpdates;
        internal readonly bool hasSegment;
        private Lucene.Index.DocumentsWriterPerThread.FlushedSegment segment;
        private bool failed = false;
        private bool published = false;
        internal FlushTicket(FrozenBufferedUpdates frozenUpdates, bool hasSegment)
        {
            this.frozenUpdates = frozenUpdates;
            this.hasSegment = hasSegment;
        }

        internal bool CanPublish()
        {
            return hasSegment == false || segment != null || failed;
        }

        internal void MarkPublished()
        {
            lock (this)
            {
                if (Asserts.Enabled && !(published == false))
                    throw new InvalidOperationException("ticket was already published - can not publish twice");
                published = true;
            }
        }

        internal void SetSegment(Lucene.Index.DocumentsWriterPerThread.FlushedSegment segment)
        {
            if (Asserts.Enabled && !(!failed))
                throw new InvalidOperationException("!failed");
            this.segment = segment;
        }

        internal void SetFailed()
        {
            if (Asserts.Enabled && !(segment == null))
                throw new InvalidOperationException("segment==null");
            failed = true;
        }

        /// <summary>
        /// Returns the flushed segment or <code>null</code> if this flush ticket doesn't have a segment.
        /// This can be the case if this ticket represents a flushed global frozen updates package.
        /// </summary>
        internal Lucene.Index.DocumentsWriterPerThread.FlushedSegment GetFlushedSegment()
        {
            return segment;
        }

        /// <summary>
        /// Returns a frozen global deletes package.
        /// </summary>
        internal FrozenBufferedUpdates GetFrozenUpdates()
        {
            return frozenUpdates;
        }
    }
}