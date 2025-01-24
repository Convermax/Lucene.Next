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

namespace Org.Apache.Lucene.Search;
public abstract class DocIdSetIterator
{
    /// <summary>
    /// An empty {@code DocIdSetIterator} instance
    /// </summary>
    public static DocIdSetIterator Empty()
    {
        return new AnonymousDocIdSetIterator();
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        internal bool exhausted = false;
        public override int Advance(int target)
        {
            if (!(!exhausted))
                throw new InvalidOperationException();
            if (!(target >= 0))
                throw new InvalidOperationException();
            exhausted = true;
            return NO_MORE_DOCS;
        }

        public override int DocID()
        {
            return exhausted ? NO_MORE_DOCS : -1;
        }

        public override int NextDoc()
        {
            if (!(!exhausted))
                throw new InvalidOperationException();
            exhausted = true;
            return NO_MORE_DOCS;
        }

        public override long Cost()
        {
            return 0;
        }
    }

    /// <summary>
    /// A {@link DocIdSetIterator} that matches all documents up to {@code maxDoc - 1}.
    /// </summary>
    public static DocIdSetIterator All(int maxDoc)
    {
        return new AnonymousDocIdSetIterator1(maxDoc);
    }

    private sealed class AnonymousDocIdSetIterator1 : DocIdSetIterator
    {
        internal int doc = -1;
        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            doc = target;
            if (doc >= maxDoc)
            {
                doc = NO_MORE_DOCS;
            }

            return doc;
        }

        public override long Cost()
        {
            return maxDoc;
        }

        private readonly int maxDoc;
        public AnonymousDocIdSetIterator1(int maxDoc)
        {
            this.maxDoc = maxDoc;
        }
    }

    /// <summary>
    /// A {@link DocIdSetIterator} that matches a range documents from minDocID (inclusive) to maxDocID
    /// (exclusive).
    /// </summary>
    public static DocIdSetIterator Range(int minDoc, int maxDoc)
    {
        if (minDoc >= maxDoc)
        {
            throw new ArgumentException("minDoc must be < maxDoc but got minDoc=" + minDoc + " maxDoc=" + maxDoc);
        }

        if (minDoc < 0)
        {
            throw new ArgumentException("minDoc must be >= 0 but got minDoc=" + minDoc);
        }

        return new AnonymousDocIdSetIterator2(minDoc, maxDoc);
    }

    private sealed class AnonymousDocIdSetIterator2 : DocIdSetIterator
    {
        private int doc = -1;
        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target < minDoc)
            {
                doc = minDoc;
            }
            else if (target >= maxDoc)
            {
                doc = NO_MORE_DOCS;
            }
            else
            {
                doc = target;
            }

            return doc;
        }

        public override long Cost()
        {
            return maxDoc - minDoc;
        }

        private readonly int minDoc;
        private readonly int maxDoc;
        public AnonymousDocIdSetIterator2(int minDoc, int maxDoc)
        {
            this.minDoc = minDoc;
            this.maxDoc = maxDoc;
        }
    }

    /// <summary>
    /// When returned by {@link #nextDoc()}, {@link #advance(int)} and {@link #docID()} it means there
    /// are no more docs in the iterator.
    /// </summary>
    public static readonly int NO_MORE_DOCS = int.MaxValue;
    /// <summary>
    /// Returns the following:
    /// 
    /// <ul>
    ///   <li><code>-1</code> if {@link #nextDoc()} or {@link #advance(int)} were not called yet.
    ///   <li>{@link #NO_MORE_DOCS} if the iterator has exhausted.
    ///   <li>Otherwise it should return the doc ID it is currently on.
    /// </ul>
    /// </summary>
    /// <remarks>@since2.9</remarks>
    public abstract int DocID();
    /// <summary>
    /// Advances to the next document in the set and returns the doc it is currently on, or {@link
    /// #NO_MORE_DOCS} if there are no more docs in the set.<br>
    /// <b>NOTE:</b> after the iterator has exhausted you should not call this method, as it may result
    /// in unpredicted behavior.
    /// </summary>
    /// <remarks>@since2.9</remarks>
    public abstract int NextDoc();
    /// <summary>
    /// Advances to the first beyond the current whose document number is greater than or equal to
    /// <i>target</i>, and returns the document number itself. Exhausts the iterator and returns {@link
    /// #NO_MORE_DOCS} if <i>target</i> is greater than the highest document number in the set.
    /// 
    /// <p>The behavior of this method is <b>undefined</b> when called with <code> target &le; current
    /// </code>, or after the iterator has exhausted. Both cases may result in unpredicted behavior.
    /// 
    /// <p>When <code> target &gt; current</code> it behaves as if written:
    /// 
    /// <pre class="prettyprint">
    /// int advance(int target) {
    ///   int doc;
    ///   while ((doc = nextDoc()) &lt; target) {
    ///   }
    ///   return doc;
    /// }
    /// </pre>
    /// 
    /// Some implementations are considerably more efficient than that.
    /// 
    /// <p><b>NOTE:</b> this method may be called with {@link #NO_MORE_DOCS} for efficiency by some
    /// Scorers. If your implementation cannot efficiently determine that it should exhaust, it is
    /// recommended that you check for that value in each call to this method.
    /// </summary>
    /// <remarks>@since2.9</remarks>
    public abstract int Advance(int target);
    /// <summary>
    /// Slow (linear) implementation of {@link #advance} relying on {@link #nextDoc()} to advance
    /// beyond the target position.
    /// </summary>
    protected int SlowAdvance(int target)
    {
        if (!(DocID() < target))
            throw new InvalidOperationException();
        int doc;
        do
        {
            doc = NextDoc();
        }
        while (doc < target);
        return doc;
    }

    /// <summary>
    /// Returns the estimated cost of this {@link DocIdSetIterator}.
    /// 
    /// <p>This is generally an upper bound of the number of documents this iterator might match, but
    /// may be a rough heuristic, hardcoded value, or otherwise completely inaccurate.
    /// </summary>
    public abstract long Cost();
}