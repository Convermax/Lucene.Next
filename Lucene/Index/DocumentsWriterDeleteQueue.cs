using System.Text;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// <para>
/// <see cref="DocumentsWriterDeleteQueue"/> is a non-blocking linked pending deletes queue. In contrast to
/// other queue implementation we only maintain the tail of the queue. A delete queue is always used
/// in a context of a set of DWPTs and a global delete pool. Each of the DWPT and the global pool
/// need to maintain their 'own' head of the queue (as a DeleteSlice instance per <see cref="DocumentsWriterPerThread"/>). The difference between the DWPT and the global pool is that the DWPT
/// starts maintaining a head once it has added its first document since for its segments private
/// deletes only the deletes after that document are relevant. The global pool instead starts
/// maintaining the head once this instance is created by taking the sentinel instance as its initial
/// head.
/// </para>
/// <para>
/// Since each <see cref="Lucene.Index.DocumentsWriterDeleteQueue.DeleteSlice"/> maintains its own head and the list is only single linked the
/// garbage collector takes care of pruning the list for us. All nodes in the list that are still
/// relevant should be either directly or indirectly referenced by one of the DWPT's private <see cref="Lucene.Index.DocumentsWriterDeleteQueue.DeleteSlice"/> or by the global <see cref="BufferedUpdates"/> slice.
/// </para>
/// <para>
/// Each DWPT as well as the global delete pool maintain their private DeleteSlice instance. In
/// the DWPT case updating a slice is equivalent to atomically finishing the document. The slice
/// update guarantees a "happens before" relationship to all other updates in the same indexing
/// session. When a DWPT updates a document it:
/// </para>
/// <list type="number">
/// <item><description>consumes a document and finishes its processing</description></item>
/// <item><description>updates its private <see cref="Lucene.Index.DocumentsWriterDeleteQueue.DeleteSlice"/> either by calling <c>UpdateSlice(DeleteSlice)</c>
///       or <c>Add(Node, DeleteSlice)</c> (if the document has a delTerm)</description></item>
/// <item><description>applies all deletes in the slice to its private <see cref="BufferedUpdates"/> and resets it</description></item>
/// <item><description>increments its internal document id</description></item>
/// </list>
/// <para>
/// The DWPT also doesn't apply its current documents delete term until it has updated its delete
/// slice which ensures the consistency of the update. If the update fails before the DeleteSlice
/// could have been updated the deleteTerm will also not be added to its private deletes neither to
/// the global deletes.
/// </para>
/// </summary>
internal sealed class DocumentsWriterDeleteQueue : IAccountable, IDisposable
{
    // the current end (latest delete operation) in the delete queue:
    private volatile INode tail;
    private volatile bool closed = false;
    /// <summary>
    /// Used to record deletes against all prior (already written to disk) segments. Whenever any
    /// segment flushes, we bundle up this set of deletes and insert into the buffered updates stream
    /// before the newly flushed segment(s).
    /// </summary>
    private readonly DocumentsWriterDeleteQueue.DeleteSlice globalSlice;
    private readonly BufferedUpdates globalBufferedUpdates;
    // only acquired to update the global deletes, pkg-private for access by tests:
    internal readonly Lock globalBufferLock = new Lock();
    internal readonly long generation;
    /// <summary>
    /// Generates the sequence number that IW returns to callers changing the index, showing the
    /// effective serialization of all operations.
    /// </summary>
    private readonly AtomicInt64 nextSeqNo;
    private readonly InfoStream infoStream;
    private /*volatile*/ long maxSeqNo = long.MaxValue;
    private readonly long startSeqNo;
    private readonly LongSupplier previousMaxSeqId;
    private bool advanced;
    internal DocumentsWriterDeleteQueue(InfoStream infoStream) : this(infoStream, 0, 1, () => 0)
    {
    }

    private DocumentsWriterDeleteQueue(InfoStream infoStream, long generation, long startSeqNo, LongSupplier previousMaxSeqId)
    {
        this.infoStream = infoStream;
        this.globalBufferedUpdates = new BufferedUpdates("global");
        this.generation = generation;
        this.nextSeqNo = new AtomicInt64(startSeqNo);
        this.startSeqNo = startSeqNo;
        this.previousMaxSeqId = previousMaxSeqId;
        long value = previousMaxSeqId();
        if (Asserts.Enabled && !(value <= startSeqNo))
            throw new InvalidOperationException("illegal max sequence ID: " + value + " start was: " + startSeqNo);
        /*
         * we use a sentinel instance as our initial tail. No slice will ever try to
         * apply this tail since the head is always omitted.
         */
        // sentinel
        tail = new Node<object>(null);
        globalSlice = new DocumentsWriterDeleteQueue.DeleteSlice(tail);
    }

    internal long AddDelete(params Query[] queries)
    {
        long seqNo = Add(new QueryArrayNode(queries));
        TryApplyGlobalSlice();
        return seqNo;
    }

    internal long AddDelete(params Term[] terms)
    {
        long seqNo = Add(new TermArrayNode(terms));
        TryApplyGlobalSlice();
        return seqNo;
    }

    internal long AddDocValuesUpdates(params DocValuesUpdate[] updates)
    {
        long seqNo = Add(new DocValuesUpdatesNode(updates));
        TryApplyGlobalSlice();
        return seqNo;
    }

    internal static Node<Term> NewNode(Term term)
    {
        return new TermNode(term);
    }

    internal static Node<Query> NewNode(Query query)
    {
        return new QueryNode(query);
    }

    internal static Node<DocValuesUpdate[]> NewNode(params DocValuesUpdate[] updates)
    {
        return new DocValuesUpdatesNode(updates);
    }

    /// <summary>
    /// invariant for document update
    /// </summary>
    internal long Add(INode deleteNode, DocumentsWriterDeleteQueue.DeleteSlice slice)
    {
        long seqNo = Add(deleteNode);
        /*
         * this is an update request where the term is the updated documents
         * delTerm. in that case we need to guarantee that this insert is atomic
         * with regards to the given delete slice. This means if two threads try to
         * update the same document with in turn the same delTerm one of them must
         * win. By taking the node we have created for our del term as the new tail
         * it is guaranteed that if another thread adds the same right after us we
         * will apply this delete next time we update our slice and one of the two
         * competing updates wins!
         */
        slice.sliceTail = deleteNode;
        if (Asserts.Enabled && !(slice.sliceHead != slice.sliceTail))
            throw new InvalidOperationException("slice head and tail must differ after add");
        // TODO doing this each time is not necessary maybe
        TryApplyGlobalSlice();
        return seqNo;
    }

    internal long Add(INode newNode)
    {
        lock (this)
        {
            EnsureOpen();
            tail.next = newNode;
            this.tail = newNode;
            return GetNextSequenceNumber();
        }
    }

    internal bool AnyChanges()
    {
        globalBufferLock.Lock();
        try
        {
            /*
             * check if all items in the global slice were applied
             * and if the global slice is up-to-date
             * and if globalBufferedUpdates has changes
             */
            return globalBufferedUpdates.Any() || !globalSlice.IsEmpty || globalSlice.sliceTail != tail || tail.next != null;
        }
        finally
        {
            globalBufferLock.Unlock();
        }
    }

    internal void TryApplyGlobalSlice()
    {
        if (globalBufferLock.TryLock())
        {
            try
            {
                EnsureOpen();
                /*
                 * The global buffer must be locked but we don't need to update them if
                 * there is an update going on right now. It is sufficient to apply the
                 * deletes that have been added after the current in-flight global slices
                 * tail the next time we can get the lock!
                 */
                if (UpdateSliceNoSeqNo(globalSlice))
                {
                    globalSlice.Apply(globalBufferedUpdates, BufferedUpdates.MaxInt);
                }
            }
            finally
            {
                globalBufferLock.Unlock();
            }
        }
    }

    internal FrozenBufferedUpdates FreezeGlobalBuffer(DocumentsWriterDeleteQueue.DeleteSlice callerSlice)
    {
        globalBufferLock.Lock();
        try
        {
            EnsureOpen();
            /*
             * Here we freeze the global buffer so we need to lock it, apply all
             * deletes in the queue and reset the global slice to let the GC prune the
             * queue.
             */
            // take the current tail make this local any
            INode currentTail = tail;
            // Changes after this call are applied later
            // and not relevant here
            if (callerSlice != null)
            {
                // Update the callers slices so we are on the same page
                callerSlice.sliceTail = currentTail;
            }

            return FreezeGlobalBufferInternal(currentTail);
        }
        finally
        {
            globalBufferLock.Unlock();
        }
    }

    /// <summary>
    /// This may freeze the global buffer unless the delete queue has already been closed. If the queue
    /// has been closed this method will return <c>null</c>
    /// </summary>
    internal FrozenBufferedUpdates MaybeFreezeGlobalBuffer()
    {
        globalBufferLock.Lock();
        try
        {
            if (closed == false)
            {
                /*
                 * Here we freeze the global buffer so we need to lock it, apply all
                 * deletes in the queue and reset the global slice to let the GC prune the
                 * queue.
                 */
                // take the current tail make this local any
                return FreezeGlobalBufferInternal(tail);
            }
            else
            {
                if (Asserts.Enabled && !(AnyChanges() == false))
                    throw new InvalidOperationException("we are closed but have changes");
                return null;
            }
        }
        finally
        {
            globalBufferLock.Unlock();
        }
    }

    private FrozenBufferedUpdates FreezeGlobalBufferInternal(INode currentTail)
    {
        if (Asserts.Enabled && !globalBufferLock.IsHeldByCurrentThread())
            throw new InvalidOperationException("globalBufferLock.IsHeldByCurrentThread()");
        if (globalSlice.sliceTail != currentTail)
        {
            globalSlice.sliceTail = currentTail;
            globalSlice.Apply(globalBufferedUpdates, BufferedUpdates.MaxInt);
        }

        if (globalBufferedUpdates.Any())
        {
            FrozenBufferedUpdates packet = new FrozenBufferedUpdates(infoStream, globalBufferedUpdates, null);
            globalBufferedUpdates.Clear();
            return packet;
        }
        else
        {
            return null;
        }
    }

    internal DocumentsWriterDeleteQueue.DeleteSlice NewSlice()
    {
        return new DocumentsWriterDeleteQueue.DeleteSlice(tail);
    }

    /// <summary>
    /// Negative result means there were new deletes since we last applied
    /// </summary>
    internal long UpdateSlice(DocumentsWriterDeleteQueue.DeleteSlice slice)
    {
        lock (this)
        {
            EnsureOpen();
            long seqNo = GetNextSequenceNumber();
            if (slice.sliceTail != tail)
            {
                // new deletes arrived since we last checked
                slice.sliceTail = tail;
                seqNo = -seqNo;
            }

            return seqNo;
        }
    }

    /// <summary>
    /// Just like updateSlice, but does not assign a sequence number
    /// </summary>
    internal bool UpdateSliceNoSeqNo(DocumentsWriterDeleteQueue.DeleteSlice slice)
    {
        if (slice.sliceTail != tail)
        {
            // new deletes arrived since we last checked
            slice.sliceTail = tail;
            return true;
        }

        return false;
    }

    private void EnsureOpen()
    {
        if (closed)
        {
            throw new ObjectDisposedException("This " + typeof(DocumentsWriterDeleteQueue).GetSimpleName() + " is already closed");
        }
    }

    public bool IsOpen => closed == false;

    public void Dispose()
    {
        lock (this)
        {
            globalBufferLock.Lock();
            try
            {
                if (AnyChanges())
                {
                    throw new InvalidOperationException("Can't close queue unless all changes are applied");
                }

                this.closed = true;
                long seqNo = nextSeqNo.Get();
                if (Asserts.Enabled && !(seqNo <= Volatile.Read(ref maxSeqNo)))
                    throw new InvalidOperationException("maxSeqNo must be greater or equal to " + seqNo + " but was " + Volatile.Read(ref maxSeqNo));
                nextSeqNo.Set(Volatile.Read(ref maxSeqNo) + 1);
            }
            finally
            {
                globalBufferLock.Unlock();
            }
        }
    }

    internal class DeleteSlice
    {
        // No need to be volatile, slices are thread captive (only accessed by one thread)!
        // we don't apply this one
        internal INode sliceHead;
        internal INode sliceTail;
        internal DeleteSlice(INode currentTail)
        {
            if (Asserts.Enabled && !(currentTail != null))
                throw new InvalidOperationException("currentTail!=null");
            /*
             * Initially this is a 0 length slice pointing to the 'current' tail of
             * the queue. Once we update the slice we only need to assign the tail and
             * have a new slice
             */
            sliceHead = sliceTail = currentTail;
        }

        internal virtual void Apply(BufferedUpdates del, int docIDUpto)
        {
            if (sliceHead == sliceTail)
            {
                // 0 length slice
                return;
            }

            /*
             * When we apply a slice we take the head and get its next as our first
             * item to apply and continue until we applied the tail. If the head and
             * tail in this slice are not equal then there will be at least one more
             * non-null node in the slice!
             */
            INode current = sliceHead;
            do
            {
                current = current.next;
                if (Asserts.Enabled && !(current != null))
                    throw new InvalidOperationException("slice property violated between the head on the tail must not be a null node");
                current.Apply(del, docIDUpto);
            }
            while (current != sliceTail);
            Reset();
        }

        internal virtual void Reset()
        {
            // Reset to a 0 length slice
            sliceHead = sliceTail;
        }

        /// <summary>
        /// Returns <c>true</c> iff the given node is identical to the slices tail, otherwise
        /// <c>false</c>.
        /// </summary>
        internal virtual bool IsTail(INode node)
        {
            return sliceTail == node;
        }

        /// <summary>
        /// Returns <c>true</c> iff the given item is identical to the item hold by the slices
        /// tail, otherwise <c>false</c>.
        /// </summary>
        internal virtual bool IsTailItem(object @object)
        {
            return sliceTail.Item == @object;
        }

        internal virtual bool IsEmpty => sliceHead == sliceTail;
    }

    /// <summary>
    /// For test purposes.
    /// </summary>
    internal int NumGlobalTermDeletes()
    {
        return globalBufferedUpdates.deleteTerms.Count;
    }

    internal void Clear()
    {
        globalBufferLock.Lock();
        try
        {
            INode currentTail = tail;
            globalSlice.sliceHead = globalSlice.sliceTail = currentTail;
            globalBufferedUpdates.Clear();
        }
        finally
        {
            globalBufferLock.Unlock();
        }
    }

    internal class Node<T> : INode
        where T : class
    {
        internal readonly T item;
        internal Node(T item)
        {
            this.item = item;
        }

        internal override object Item => item;

        internal override void Apply(BufferedUpdates bufferedDeletes, int docIDUpto)
        {
            throw new InvalidOperationException("sentinel item must never be applied");
        }

        internal virtual bool IsDelete => true;
    }

    internal abstract class INode
    {
        internal volatile INode next;
        internal abstract object Item { get; }

        internal abstract void Apply(BufferedUpdates del, int docIDUpto);
    }

    private sealed class TermNode : Node<Term>
    {
        internal TermNode(Term term) : base(term)
        {
        }

        internal override void Apply(BufferedUpdates bufferedDeletes, int docIDUpto)
        {
            bufferedDeletes.AddTerm(item, docIDUpto);
        }

        public override string ToString()
        {
            return "del=" + item;
        }
    }

    private sealed class QueryNode : Node<Query>
    {
        internal QueryNode(Query query) : base(query)
        {
        }

        internal override void Apply(BufferedUpdates bufferedDeletes, int docIDUpto)
        {
            bufferedDeletes.AddQuery(item, docIDUpto);
        }

        public override string ToString()
        {
            return "del=" + item;
        }
    }

    private sealed class QueryArrayNode : Node<Query[]>
    {
        internal QueryArrayNode(Query[] query) : base(query)
        {
        }

        internal override void Apply(BufferedUpdates bufferedUpdates, int docIDUpto)
        {
            foreach (Query query in item)
            {
                bufferedUpdates.AddQuery(query, docIDUpto);
            }
        }
    }

    private sealed class TermArrayNode : Node<Term[]>
    {
        internal TermArrayNode(Term[] term) : base(term)
        {
        }

        internal override void Apply(BufferedUpdates bufferedUpdates, int docIDUpto)
        {
            foreach (Term term in item)
            {
                bufferedUpdates.AddTerm(term, docIDUpto);
            }
        }

        public override string ToString()
        {
            return "dels=" + Arrays.ToString(item);
        }
    }

    private sealed class DocValuesUpdatesNode : Node<DocValuesUpdate[]>
    {
        internal DocValuesUpdatesNode(params DocValuesUpdate[] updates) : base(updates)
        {
        }

        internal override void Apply(BufferedUpdates bufferedUpdates, int docIDUpto)
        {
            foreach (DocValuesUpdate update in item)
            {
                switch (update.type)
                {
                    case DocValuesType.Numeric:
                    case DocValuesType.SortedNumeric:
                        // a sorted-numeric update carries a single value, so it shares the numeric update
                        // object and buffer
                        bufferedUpdates.AddNumericUpdate((DocValuesUpdate.NumericDocValuesUpdate)update, docIDUpto);
                        break;
                    case DocValuesType.Binary:
                        bufferedUpdates.AddBinaryUpdate((DocValuesUpdate.BinaryDocValuesUpdate)update, docIDUpto);
                        break;
                    case DocValuesType.None:
                    case DocValuesType.Sorted:
                    case DocValuesType.SortedSet:
                    default:
                        throw new ArgumentException(update.type.Name() + " DocValues updates not supported yet!");
                }
            }
        }

        internal override bool IsDelete => false;

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("docValuesUpdates: ");
            if (item.Length > 0)
            {
                sb.Append("term=").Append(item[0].term).Append("; updates: [");
                foreach (DocValuesUpdate update in item)
                {
                    sb.Append(update.field).Append(':').Append(update.ValueToString()).Append(',');
                }

                sb[sb.Length - 1] = ']';
            }

            return sb.ToString();
        }
    }

    public int BufferedUpdatesTermsSize
    {
        get
        {
            // Trusted final
            Lock @lock = globalBufferLock;
            @lock.Lock();
            try
            {
                INode currentTail = tail;
                if (globalSlice.sliceTail != currentTail)
                {
                    globalSlice.sliceTail = currentTail;
                    globalSlice.Apply(globalBufferedUpdates, BufferedUpdates.MaxInt);
                }

                return globalBufferedUpdates.deleteTerms.Count;
            }
            finally
            {
                @lock.Unlock();
            }
        }
    }

    public long RamBytesUsed => globalBufferedUpdates.RamBytesUsed;

    public override string ToString()
    {
        return "DWDQ: [ generation: " + generation + " ]";
    }

    public long GetNextSequenceNumber()
    {
        long seqNo = nextSeqNo.GetAndIncrement();
        if (Asserts.Enabled && !(seqNo <= Volatile.Read(ref maxSeqNo)))
            throw new InvalidOperationException("seqNo=" + seqNo + " vs maxSeqNo=" + Volatile.Read(ref maxSeqNo));
        return seqNo;
    }

    internal long LastSequenceNumber => nextSeqNo.Get() - 1;

    /// <summary>
    /// Inserts a gap in the sequence numbers. This is used by IW during flush or commit to ensure any
    /// in-flight threads get sequence numbers inside the gap
    /// </summary>
    internal void SkipSequenceNumbers(long jump)
    {
        nextSeqNo.AddAndGet(jump);
    }

    /// <summary>
    /// Returns the maximum completed seq no for this queue.
    /// </summary>
    internal long MaxCompletedSeqNo
    {
        get
        {
            if (startSeqNo < nextSeqNo.Get())
            {
                return LastSequenceNumber;
            }
            else
            {
                // if we haven't advanced the seqNo make sure we fall back to the previous queue
                long value = previousMaxSeqId();
                if (Asserts.Enabled && !(value < startSeqNo))
                    throw new InvalidOperationException("illegal max sequence ID: " + value + " start was: " + startSeqNo);
                return value;
            }
        }
    }

    // we use a static method to get this lambda since we previously introduced a memory leak since it
    // would
    // implicitly reference this.nextSeqNo which holds on to this del queue. see LUCENE-9478 for
    // reference
    private static LongSupplier GetPrevMaxSeqIdSupplier(AtomicInt64 nextSeqNo)
    {
        return () => nextSeqNo.Get() - 1;
    }

    /// <summary>
    /// Advances the queue to the next queue on flush. This carries over the generation to the next
    /// queue and set the <see cref="MaxSeqNo"/> based on the given maxNumPendingOps. This method can
    /// only be called once, subsequently the returned queue should be used.
    /// </summary>
    /// <param name="maxNumPendingOps">the max number of possible concurrent operations that will execute on
    ///     this queue after it was advanced. This corresponds to the number of DWPTs that own the
    ///     current queue at the moment when this queue is advanced since each these DWPTs can
    ///     increment the seqId after we advanced it.</param>
    /// <returns>a new queue as a successor of this queue.</returns>
    internal DocumentsWriterDeleteQueue AdvanceQueue(int maxNumPendingOps)
    {
        lock (this)
        {
            if (advanced)
            {
                throw new InvalidOperationException("queue was already advanced");
            }

            advanced = true;
            long seqNo = LastSequenceNumber + maxNumPendingOps + 1;
            Volatile.Write(ref maxSeqNo, seqNo);
            return new DocumentsWriterDeleteQueue(infoStream, generation + 1, seqNo + 1, GetPrevMaxSeqIdSupplier(nextSeqNo));
        }
    }

    /// <summary>
    /// Returns the maximum sequence number for this queue. This value will change once this queue is
    /// advanced.
    /// </summary>
    internal long MaxSeqNo => Volatile.Read(ref maxSeqNo);

    /// <summary>
    /// Returns <c>true</c> if it was advanced.
    /// </summary>
    internal bool IsAdvanced
    {
        get
        {
            lock (this)
            {
                return advanced;
            }
        }
    }
}
