using static Lucene.Search.DocIdSetIterator;
// javadocs

namespace Lucene.Index;

/// <summary>
/// Utility class to help merging documents from sub-readers according to either simple concatenated
/// (unsorted) order, or by a specified index-time sort, skipping deleted documents and remapping
/// non-deleted documents.
/// </summary>
public abstract class DocIDMerger<T>
    where T : DocIDMerger<T>.Sub
{
    /// <summary>
    /// Represents one sub-reader being merged
    /// </summary>
    public abstract class Sub
    {
        /// <summary>
        /// Mapped doc ID
        /// </summary>
        public int MappedDocID;
        /// <summary>
        /// Map from old to new doc IDs
        /// </summary>
        public readonly MergeState.DocMap DocMap;
        /// <summary>
        /// Sole constructor
        /// </summary>
        protected Sub(MergeState.DocMap docMap)
        {
            this.DocMap = docMap;
        }

        /// <summary>
        /// Returns the next document ID from this sub reader, and <c>DocIdSetIterator.NoMoreDocs</c>
        /// when done
        /// </summary>
        public abstract int NextDoc();
        /// <summary>
        /// Like <see cref="NextDoc()"/> but skips over unmapped docs and returns the next mapped doc ID, or
        /// <c>DocIdSetIterator.NoMoreDocs</c> when exhausted. This method sets <c>MappedDocID</c>
        /// as a side effect.
        /// </summary>
        public int NextMappedDoc()
        {
            while (true)
            {
                int doc = NextDoc();
                if (doc == NoMoreDocs)
                {
                    return this.MappedDocID = NoMoreDocs;
                }

                int mappedDoc = DocMap(doc);
                if (mappedDoc != -1)
                {
                    return this.MappedDocID = mappedDoc;
                }
            }
        }
    }

    /// <summary>
    /// Construct this from the provided subs, specifying the maximum sub count
    /// </summary>
    public static DocIDMerger<T> Of<T>(IList<T> subs, int maxCount, bool indexIsSorted)
        where T : DocIDMerger<T>.Sub
    {
        if (indexIsSorted && maxCount > 1)
        {
            return new DocIDMerger<T>.SortedDocIDMerger(subs, maxCount);
        }
        else
        {
            return new DocIDMerger<T>.SequentialDocIDMerger(subs);
        }
    }

    /// <summary>
    /// Construct this from the provided subs
    /// </summary>
    public static DocIDMerger<T> Of<T>(IList<T> subs, bool indexIsSorted)
        where T : DocIDMerger<T>.Sub
    {
        return Of(subs, subs.Count, indexIsSorted);
    }

    /// <summary>
    /// Reuse API, currently only used by postings during merge
    /// </summary>
    public abstract void Reset();
    /// <summary>
    /// Returns null when done. <b>NOTE:</b> after the iterator has exhausted you should not call this
    /// method, as it may result in unpredicted behavior.
    /// </summary>
    public abstract T Next();
    private DocIDMerger()
    {
    }

    private class SequentialDocIDMerger : DocIDMerger<T>
    {
        private readonly IList<T> subs;
        private T current;
        private int nextIndex;
        internal SequentialDocIDMerger(IList<T> subs)
        {
            this.subs = subs;
            Reset();
        }

        public override void Reset()
        {
            if (subs.Count > 0)
            {
                current = subs[0];
                nextIndex = 1;
            }
            else
            {
                current = null;
                nextIndex = 0;
            }
        }

        public override T Next()
        {
            while (current.NextMappedDoc() == NoMoreDocs)
            {
                if (nextIndex == subs.Count)
                {
                    current = null;
                    return null;
                }

                current = subs[nextIndex];
                nextIndex++;
            }

            return current;
        }
    }

    /// <summary>
    /// Java keeps the subs in a priority queue. Here a heap of numbers takes its place, the next document of a sub above, and the place of the sub below: they are
    /// compared without a call and without looking into the sub, once or more for every document and every posting of a sorted merge.
    /// </summary>
    private class SortedDocIDMerger : DocIDMerger<T>
    {
        private readonly T[] subs;
        private T current;
        private int currentSub;

        // from 1 on, the smallest first
        private readonly long[] queue;
        private int queueSize;
        private int queueMinDocID;
        internal SortedDocIDMerger(IList<T> subs, int maxCount)
        {
            if (maxCount <= 1)
            {
                throw new ArgumentException();
            }

            this.reusedSubs = subs;
            this.subs = new T[maxCount];
            queue = new long[maxCount + 1];
            Reset();
        }

        // its owner may fill it anew before a reset
        private readonly IList<T> reusedSubs;

        public override void Reset()
        {
            queueSize = 0;
            current = null;
            int count = reusedSubs.Count;
            for (int i = 0; i < count; i++)
            {
                T sub = subs[i] = reusedSubs[i];
                if (i == 0)
                {
                    // by setting mappedDocID = -1, this entry is guaranteed to be the top of the queue
                    // so the first call to next() will advance it
                    sub.MappedDocID = -1;
                    current = sub;
                    currentSub = 0;
                }
                else if (sub.NextMappedDoc() != NoMoreDocs)
                {
                    Insert(Entry(sub.MappedDocID, i));
                } // else all docs in this sub were deleted; do not add it to the queue!
            }

            SetQueueMinDocID();
        }

        public override T Next()
        {
            int nextDoc = current.NextMappedDoc();
            if (nextDoc < queueMinDocID)
            {
                // This should be the common case when index sorting is either disabled, or enabled on a
                // low-cardinality field, or enabled on a field that correlates with index order.
                return current;
            }

            if (nextDoc == NoMoreDocs && queueSize == 0)
            {
                return current = null;
            }

            // queue cannot be empty here: if it were, queueMinDocID == NoMoreDocs, and any valid
            // nextDoc would satisfy nextDoc < queueMinDocID, taking the fast path above
            int nextSub = (int)queue[1];
            ReplaceTop(nextDoc == NoMoreDocs ? queue[queueSize--] : Entry(nextDoc, currentSub));
            currentSub = nextSub;
            SetQueueMinDocID();
            return current = subs[nextSub];
        }

        private static long Entry(int doc, int sub) => (long)doc << 32 | (uint)sub;

        private void SetQueueMinDocID()
        {
            queueMinDocID = queueSize > 0 ? (int)(queue[1] >> 32) : NoMoreDocs;
        }

        private void Insert(long entry)
        {
            int i = ++queueSize;
            for (; i > 1 && entry < queue[i >> 1]; i >>= 1)
            {
                queue[i] = queue[i >> 1];
            }

            queue[i] = entry;
        }

        private void ReplaceTop(long entry)
        {
            long[] queue = this.queue;
            int size = queueSize, i = 1;
            for (int child = 2; child <= size; child = i << 1)
            {
                if (child < size && queue[child + 1] < queue[child])
                {
                    child++;
                }

                if (entry <= queue[child])
                {
                    break;
                }

                queue[i] = queue[child];
                i = child;
            }

            queue[i] = entry;
        }
    }
}
