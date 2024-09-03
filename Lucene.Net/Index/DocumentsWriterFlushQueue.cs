using static Org.Apache.Lucene.Index.DocumentsWriterPerThread;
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
internal sealed class DocumentsWriterFlushQueue
{
    private readonly Queue<FlushTicket> queue = new ArrayDeque();
    // constructed ie. queue.size would not reflect it.
    private readonly AtomicInt32 ticketCount = new AtomicInt32();
    private readonly ReentrantLock purgeLock = new ReentrantLock();
    internal FlushTicket AddTicket(Func<FlushTicket> ticketSupplier)
    {
        lock (this)
        {
            // first inc the ticket count - freeze opens a window for #anyChanges to fail
            IncTickets();
            bool success = false;
            try
            {
                FlushTicket ticket = ticketSupplier.Get();
                if (ticket != null)
                {
                    // no need to publish anything if we don't have any frozen updates
                    queue.Add(ticket);
                    success = true;
                }

                return ticket;
            }
            finally
            {
                if (!success)
                {
                    DecTickets();
                }
            }
        }
    }

    private void IncTickets()
    {
        int numTickets = ticketCount.IncrementAndGet();
    }

    private void DecTickets()
    {
        int numTickets = ticketCount.DecrementAndGet();
    }

    internal void AddSegment(FlushTicket ticket, Org.Apache.Lucene.Index.DocumentsWriterPerThread.FlushedSegment segment)
    {
        lock (this)
        {
            // is passed to the flush ticket
            ticket.SetSegment(segment);
        }
    }

    internal void MarkTicketFailed(FlushTicket ticket)
    {
        lock (this)
        {
            // to free the queue we mark tickets as failed just to clean up the queue.
            ticket.SetFailed();
        }
    }

    internal bool HasTickets()
    {
        return ticketCount.Get() != 0;
    }

    private void InnerPurge(IOConsumer<FlushTicket> consumer)
    {
        while (true)
        {
            FlushTicket head;
            bool canPublish;
            lock (this)
            {
                head = queue.Peek();
                // do this synced
                canPublish = head != null && head.CanPublish();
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
                    consumer.Accept(head);
                }
                finally
                {
                    lock (this)
                    {
                        // finally remove the published ticket from the queue
                        FlushTicket poll = queue.Poll();
                        DecTickets();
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
        private readonly bool hasSegment;
        private Org.Apache.Lucene.Index.DocumentsWriterPerThread.FlushedSegment segment;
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
                published = true;
            }
        }

        private void SetSegment(Org.Apache.Lucene.Index.DocumentsWriterPerThread.FlushedSegment segment)
        {
            this.segment = segment;
        }

        private void SetFailed()
        {
            failed = true;
        }

        /// <summary>
        /// Returns the flushed segment or <code>null</code> if this flush ticket doesn't have a segment.
        /// This can be the case if this ticket represents a flushed global frozen updates package.
        /// </summary>
        internal Org.Apache.Lucene.Index.DocumentsWriterPerThread.FlushedSegment GetFlushedSegment()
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