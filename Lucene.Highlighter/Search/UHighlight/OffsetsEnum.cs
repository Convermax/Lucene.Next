using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

/// <summary>
/// An enumeration/iterator of a term and its offsets for use by <see cref="FieldHighlighter"/>. It is
/// advanced and is placed in a priority queue by <see cref="FieldHighlighter.HighlightOffsetsEnums(OffsetsEnum)"/> based on the start offset.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class OffsetsEnum : IComparable<OffsetsEnum>, IDisposable
{
    // note: the ordering clearly changes as the postings enum advances
    // note: would be neat to use some Comparator utilities with method
    //  references but our methods throw IOException
    public virtual int CompareTo(OffsetsEnum other)
    {
        try
        {
            int cmp = StartOffset().CompareTo(other.StartOffset());
            if (cmp != 0)
            {
                return cmp; // vast majority of the time we return here.
            }

            cmp = EndOffset().CompareTo(other.EndOffset());
            if (cmp != 0)
            {
                return cmp;
            }

            BytesRef thisTerm = this.Term;
            BytesRef otherTerm = other.Term;
            if (thisTerm == null || otherTerm == null)
            {
                if (thisTerm == null && otherTerm == null)
                {
                    return 0;
                }
                else if (thisTerm == null)
                {
                    return 1; // put "this" (wildcard mtq enum) last
                }
                else
                {
                    return -1;
                }
            }

            return thisTerm.CompareTo(otherTerm);
        }
        catch (IOException e)
        {
            throw new Exception(e.Message, e);
        }
    }

    /// <summary>
    /// Advances to the next position and returns true, or if can't then returns false. Note that the
    /// initial state of this class is not positioned.
    /// </summary>
    public abstract bool NextPosition();

    /// <summary>
    /// An estimate of the number of occurrences of this term/OffsetsEnum.
    /// </summary>
    public abstract int Freq();

    /// <summary>
    /// The term at this position. This BytesRef is safe to continue to refer to, even after we move to
    /// the next position.
    /// </summary>
    /// <seealso cref="Passage.MatchTerms"/>
    public abstract BytesRef Term { get; }

    public abstract int StartOffset();

    public abstract int EndOffset();

    public virtual void Dispose()
    {
    }

    public override string ToString()
    {
        string name = GetType().GetSimpleName();
        string offset = "";
        try
        {
            offset = ",[" + StartOffset() + "-" + EndOffset() + "]";
        }
        catch (Exception)
        {
            // ignore; for debugging only
        }

        try
        {
            return name + "(term:" + Term.Utf8ToString() + offset + ")";
        }
        catch (Exception)
        {
            return name;
        }
    }

    /// <summary>
    /// Based on a <see cref="PostingsEnum"/> -- the typical/standard OE impl.
    /// </summary>
    public class OfPostings : OffsetsEnum
    {
        private readonly BytesRef term;
        private readonly PostingsEnum postingsEnum; // with offsets
        private readonly int freq;

        private int posCounter;

        public OfPostings(BytesRef term, int freq, PostingsEnum postingsEnum)
        {
            this.term = Objects.RequireNonNull(term);
            this.postingsEnum = Objects.RequireNonNull(postingsEnum);
            this.freq = freq;
            this.posCounter = this.postingsEnum.Freq;
        }

        public OfPostings(BytesRef term, PostingsEnum postingsEnum) : this(term, postingsEnum.Freq, postingsEnum)
        {
        }

        public virtual PostingsEnum PostingsEnum => postingsEnum;

        public override bool NextPosition()
        {
            if (posCounter > 0)
            {
                posCounter--;
                postingsEnum.NextPosition(); // note: we don't need to save the position
                return true;
            }
            else
            {
                return false;
            }
        }

        public override BytesRef Term => term;

        public override int StartOffset()
        {
            return postingsEnum.StartOffset;
        }

        public override int EndOffset()
        {
            return postingsEnum.EndOffset;
        }

        public override int Freq()
        {
            return freq;
        }
    }

    /// <summary>
    /// Based on a <see cref="IMatchesIterator"/> with submatches.
    /// </summary>
    public class OfMatchesIteratorWithSubs : OffsetsEnum
    {
        // Either CachedOE impls (which are the submatches) or OfMatchesIterator impls
        private readonly JavaPriorityQueue<OffsetsEnum> pendingQueue = new JavaPriorityQueue<OffsetsEnum>();
        private readonly Dictionary<Query, BytesRef> queryToTermMap = new Dictionary<Query, BytesRef>();

        public OfMatchesIteratorWithSubs(IMatchesIterator matchesIterator)
        {
            pendingQueue.Offer(new OfMatchesIterator(matchesIterator, () => QueryToTerm(matchesIterator.Query)));
        }

        public override bool NextPosition()
        {
            OffsetsEnum formerHeadOE = pendingQueue.Poll(); // removes the head
            if (formerHeadOE is CachedOE)
            {
                // we're done with the former head.  CachedOE's are one use only.
                // Look at the new head...
                OffsetsEnum newHeadOE = pendingQueue.Peek();
                if (newHeadOE is OfMatchesIterator newHeadMiOE)
                {
                    // We found the matchesIterator.  Requires processing.
                    // May or may not remove or re-queue itself
                    NextWhenMatchesIterator(newHeadMiOE);
                } // else new head is a CacheOE or no more.  Nothing to do with it.
            }
            else
            { // formerHeadOE is OfMatchesIterator; advance it
                OfMatchesIterator miOE = (OfMatchesIterator)formerHeadOE;
                if (miOE.NextPosition())
                {
                    NextWhenMatchesIterator(miOE); // requires processing.  May or may not re-enqueue itself
                }
            }

            return pendingQueue.IsEmpty == false;
        }

        private void NextWhenMatchesIterator(OfMatchesIterator miOE)
        {
            bool isHead = miOE == pendingQueue.Peek();
            IMatchesIterator subMatches = miOE.matchesIterator.GetSubMatches();
            if (subMatches != null)
            {
                // remove this miOE from the queue, add it's submatches, next() it, then re-enqueue it
                if (isHead)
                {
                    pendingQueue.Poll(); // remove
                }

                EnqueueCachedMatches(subMatches);

                if (miOE.NextPosition())
                {
                    pendingQueue.Offer(miOE);
                    if (Asserts.Enabled && !(pendingQueue.Peek() != miOE))
                        throw new InvalidOperationException("pendingQueue.Peek()!=miOE"); // miOE should follow cached entries
                }
            }
            else
            { // else has no subMatches.  It will stay enqueued.
                if (!isHead)
                {
                    pendingQueue.Offer(miOE);
                } // else it's *already* in pendingQueue
            }
        }

        private bool EnqueueCachedMatches(IMatchesIterator thisMI)
        {
            if (thisMI == null)
            {
                return false;
            }
            else
            {
                while (thisMI.Next())
                {
                    if (false == EnqueueCachedMatches(thisMI.GetSubMatches()))
                    { // recursion
                        // if no sub-matches then add ourselves
                        pendingQueue.Offer(new CachedOE(QueryToTerm(thisMI.Query), thisMI.StartOffset, thisMI.EndOffset));
                    }
                }

                return true;
            }
        }

        /// <summary>
        /// Maps a Query from <see cref="IMatchesIterator.Query"/> to <see cref="OffsetsEnum.Term"/>. See
        /// <see cref="Passage.MatchTerms"/>.
        /// </summary>
        private BytesRef QueryToTerm(Query query)
        {
            // compute an approximate BytesRef term of a Query.  We cache this since we're likely to see
            // the same query again.
            // Our approach is to visit each matching term in order, concatenating them with an adjoining
            // space.
            //  If we don't have any (perhaps due to an MTQ like a wildcard) then we fall back on the
            // toString() of the query.
            return queryToTermMap.ComputeIfAbsent(query, (Query q) =>
            {
                BytesRefBuilder bytesRefBuilder = new BytesRefBuilder();
                q.Visit(new AnonymousQueryVisitor(bytesRefBuilder));
                if (bytesRefBuilder.Length > 0)
                {
                    return bytesRefBuilder.Get();
                }
                // fallback:  (likely a MultiTermQuery)
                return new BytesRef(q.ToString());
            });
        }

        private sealed class AnonymousQueryVisitor(BytesRefBuilder bytesRefBuilder) : QueryVisitor
        {
            public override void ConsumeTerms(Query query, params Term[] terms)
            {
                foreach (Term term in terms)
                {
                    if (bytesRefBuilder.Length > 0)
                    {
                        bytesRefBuilder.Append((byte)' ');
                    }

                    bytesRefBuilder.Append(term.Bytes);
                }
            }
        }

        public override int Freq()
        {
            return pendingQueue.Peek().Freq();
        }

        public override BytesRef Term => pendingQueue.Peek().Term;

        public override int StartOffset()
        {
            return pendingQueue.Peek().StartOffset();
        }

        public override int EndOffset()
        {
            return pendingQueue.Peek().EndOffset();
        }

        private class CachedOE : OffsetsEnum
        {
            internal readonly BytesRef term;
            internal readonly int startOffset;
            internal readonly int endOffset;

            internal CachedOE(BytesRef term, int startOffset, int endOffset)
            {
                this.term = term;
                this.startOffset = startOffset;
                this.endOffset = endOffset;
            }

            public override bool NextPosition()
            {
                return false;
            }

            public override int Freq()
            {
                return 1; // documented short-coming of MatchesIterator based UnifiedHighlighter
            }

            public override BytesRef Term => term;

            public override int StartOffset()
            {
                return startOffset;
            }

            public override int EndOffset()
            {
                return endOffset;
            }
        }
    }

    /// <summary>
    /// Based on a <see cref="IMatchesIterator"/>; does not look at submatches.
    /// </summary>
    public class OfMatchesIterator : OffsetsEnum
    {
        internal readonly IMatchesIterator matchesIterator;
        private readonly Func<BytesRef> termSupplier;

        public OfMatchesIterator(IMatchesIterator matchesIterator, Func<BytesRef> termSupplier)
        {
            this.matchesIterator = matchesIterator;
            this.termSupplier = termSupplier;
        }

        public override bool NextPosition()
        {
            return matchesIterator.Next();
        }

        public override int Freq()
        {
            return 1; // documented short-coming of MatchesIterator based UnifiedHighlighter
        }

        public override BytesRef Term => termSupplier();

        public override int StartOffset()
        {
            return matchesIterator.StartOffset;
        }

        public override int EndOffset()
        {
            return matchesIterator.EndOffset;
        }
    }

    /// <summary>
    /// Empty enumeration
    /// </summary>
    public static readonly OffsetsEnum Empty = new AnonymousOffsetsEnum();

    private sealed class AnonymousOffsetsEnum() : OffsetsEnum
    {
        public override bool NextPosition()
        {
            return false;
        }

        public override BytesRef Term
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int StartOffset()
        {
            throw new NotSupportedException();
        }

        public override int EndOffset()
        {
            throw new NotSupportedException();
        }

        public override int Freq()
        {
            return 0;
        }
    }

    /// <summary>
    /// A view over several OffsetsEnum instances, merging them in-place
    /// </summary>
    // If OffsetsEnum and MatchesIterator ever truly merge then this could go away in lieu of
    // DisjunctionMatchesIterator
    public class MultiOffsetsEnum : OffsetsEnum
    {
        private readonly JavaPriorityQueue<OffsetsEnum> queue;
        private bool started = false;

        public MultiOffsetsEnum(IList<OffsetsEnum> inner)
        {
            this.queue = new JavaPriorityQueue<OffsetsEnum>();
            foreach (OffsetsEnum oe in inner)
            {
                if (oe.NextPosition())
                    this.queue.Offer(oe);
            }
        }

        public override bool NextPosition()
        {
            if (started == false)
            {
                started = true;
                return this.queue.Count > 0;
            }

            if (this.queue.Count > 0)
            {
                OffsetsEnum top = this.queue.Poll();
                if (top.NextPosition())
                {
                    this.queue.Offer(top);
                    return true;
                }
                else
                {
                    top.Dispose();
                }

                return this.queue.Count > 0;
            }

            return false;
        }

        public override BytesRef Term => this.queue.Peek().Term;

        public override int StartOffset()
        {
            return this.queue.Peek().StartOffset();
        }

        public override int EndOffset()
        {
            return this.queue.Peek().EndOffset();
        }

        public override int Freq()
        {
            return this.queue.Peek().Freq();
        }

        public override void Dispose()
        {
            // most child enums will have been closed in .nextPosition()
            // here all remaining non-exhausted enums are closed
            IOUtils.Dispose(queue.ToArray());
        }
    }
}
