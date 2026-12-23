using static Lucene.Search.DocIdSetIterator;
// javadocs
using Lucene.Search;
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
public abstract class DocIDMerger<T>
    where T: DocIDMerger<T>.Sub
{
    /// <summary>
    /// Represents one sub-reader being merged
    /// </summary>
    public abstract class Sub
    {
        /// <summary>
        /// Mapped doc ID
        /// </summary>
        public int mappedDocID;
        /// <summary>
        /// Map from old to new doc IDs
        /// </summary>
        public readonly MergeState.DocMap docMap;
        /// <summary>
        /// Sole constructor
        /// </summary>
        protected Sub(MergeState.DocMap docMap)
        {
            this.docMap = docMap;
        }

        /// <summary>
        /// Returns the next document ID from this sub reader, and {@link DocIdSetIterator#NO_MORE_DOCS}
        /// when done
        /// </summary>
        public abstract int NextDoc();
        /// <summary>
        /// Like {@link #nextDoc()} but skips over unmapped docs and returns the next mapped doc ID, or
        /// {@link DocIdSetIterator#NO_MORE_DOCS} when exhausted. This method sets {@link #mappedDocID}
        /// as a side effect.
        /// </summary>
        public int NextMappedDoc()
        {
            while (true)
            {
                int doc = NextDoc();
                if (doc == NO_MORE_DOCS)
                {
                    return this.mappedDocID = NO_MORE_DOCS;
                }

                int mappedDoc = docMap(doc);
                if (mappedDoc != -1)
                {
                    return this.mappedDocID = mappedDoc;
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
            while (current.NextMappedDoc() == NO_MORE_DOCS)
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

    private class SortedDocIDMerger : DocIDMerger<T>
    {
        private readonly IList<T> subs;
        private T current;
        private readonly PriorityQueue<T> queue;
        private int queueMinDocID;
        internal SortedDocIDMerger(IList<T> subs, int maxCount)
        {
            if (maxCount <= 1)
            {
                throw new ArgumentException();
            }

            this.subs = subs;
            queue = PriorityQueue<T>.UsingComparator(maxCount - 1, WrapperUtils.Create<T>((a, b) =>
            {
                if (Asserts.Enabled && !(a.mappedDocID != b.mappedDocID))
                    throw new InvalidOperationException("a.mappedDocID!=b.mappedDocID");
                return a.mappedDocID.CompareTo(b.mappedDocID);
            }));
            Reset();
        }

        private void SetQueueMinDocID()
        {
            if (queue.Size() > 0)
            {
                queueMinDocID = queue.Top().mappedDocID;
            }
            else
            {
                queueMinDocID = DocIdSetIterator.NO_MORE_DOCS;
            }
        }

        public override void Reset()
        {
            // caller may not have fully consumed the queue:
            queue.Clear();
            current = null;
            bool first = true;
            foreach (T sub in subs)
            {
                if (first)
                {
                    // by setting mappedDocID = -1, this entry is guaranteed to be the top of the queue
                    // so the first call to next() will advance it
                    sub.mappedDocID = -1;
                    current = sub;
                    first = false;
                }
                else if (sub.NextMappedDoc() != NO_MORE_DOCS)
                {
                    queue.Add(sub);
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

            if (nextDoc == NO_MORE_DOCS)
            {
                if (queue.Size() == 0)
                {
                    current = null;
                }
                else
                {
                    current = queue.Pop();
                }
            }
            else
            {
                // queue cannot be empty here: if it were, queueMinDocID == NO_MORE_DOCS, and any valid
                // nextDoc would satisfy nextDoc < queueMinDocID, taking the fast path above
                if (Asserts.Enabled && !(queueMinDocID == queue.Top().mappedDocID))
                    throw new InvalidOperationException("queueMinDocID==queue.Top().mappedDocID");
                if (Asserts.Enabled && !(nextDoc > queueMinDocID))
                    throw new InvalidOperationException("nextDoc>queueMinDocID");
                T newCurrent = queue.Top();
                queue.UpdateTop(current);
                current = newCurrent;
            }

            SetQueueMinDocID();
            return current;
        }
    }
}
