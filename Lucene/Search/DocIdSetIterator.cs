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

namespace Lucene.Search;
public abstract class DocIdSetIterator
{
    /// <summary>
    /// An empty {@code DocIdSetIterator} instance
    /// </summary>
    public static DocIdSetIterator Empty()
    {
        return new RangeDocIdSetIterator(0, 0);
    }

    /// <summary>
    /// A {@link DocIdSetIterator} that matches all documents up to {@code maxDoc - 1}.
    /// </summary>
    public static DocIdSetIterator All(int maxDoc)
    {
        if (maxDoc < 0)
        {
            throw new ArgumentException("maxDoc must be >= 0, but got maxDoc=" + maxDoc);
        }

        return new RangeDocIdSetIterator(0, maxDoc);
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

        return new RangeDocIdSetIterator(minDoc, maxDoc);
    }

    private class RangeDocIdSetIterator : AbstractDocIdSetIterator
    {
        private readonly int minDoc, maxDoc;
        internal RangeDocIdSetIterator(int minDoc, int maxDoc)
        {
            // advance relies on minDoc <= maxDoc for correctness
            if (Asserts.Enabled && !(minDoc <= maxDoc))
                throw new InvalidOperationException("minDoc<=maxDoc");
            this.minDoc = minDoc;
            this.maxDoc = maxDoc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target >= maxDoc)
            {
                doc = NO_MORE_DOCS;
            }
            else if (target < minDoc)
            {
                doc = minDoc;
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

        public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
        {
            if (Asserts.Enabled && !(offset <= doc))
                throw new InvalidOperationException("offset<=doc");
            upTo = Math.Min(upTo, maxDoc);
            if (upTo > doc)
            {
                bitSet.Set(doc - offset, upTo - offset);
                Advance(upTo);
            }
        }

        public override int DocIDRunEnd()
        {
            return maxDoc;
        }
    }

    /// <summary>
    /// When returned by {@link #nextDoc()}, {@link #advance(int)} and {@link #docID()} it means there
    /// are no more docs in the iterator.
    /// </summary>
    public const int NO_MORE_DOCS = int.MaxValue;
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
    /// <pre><code class="language-java">
    /// int advance(int target) {
    ///   int doc;
    ///   while ((doc = nextDoc()) &lt; target) {
    ///   }
    ///   return doc;
    /// }
    /// </code></pre>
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
        if (Asserts.Enabled && !(DocID() < target))
            throw new InvalidOperationException("DocID()<target");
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
    /// <summary>
    /// Load doc IDs into a {@link FixedBitSet}. This should behave exactly as if implemented as below,
    /// which is the default implementation:
    /// 
    /// <pre><code class="language-java">
    /// for (int doc = docID(); doc &lt; upTo; doc = nextDoc()) {
    ///   bitSet.set(doc - offset);
    /// }
    /// </code></pre>
    /// 
    /// <p><b>Note</b>: {@code offset} must be less than or equal to the {@link #docID() current doc
    /// ID}. Behaviour is undefined if this iterator is unpositioned.
    /// 
    /// <p><b>Note</b>: It is important not to clear bits from {@code bitSet} that may be already set.
    /// 
    /// <p><b>Note</b>: {@code offset} may be negative.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public virtual void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
    {
        if (Asserts.Enabled && !(offset <= DocID()))
            throw new InvalidOperationException("offset=" + offset + " docID()=" + DocID() + " upTo=" + upTo);
        for (int doc = DocID(); doc < upTo; doc = NextDoc())
        {
            bitSet.Set(doc - offset);
        }
    }

    /// <summary>
    /// Copy doc IDs of this iterator into the given array, starting at the current {@link #docID()}
    /// and stopping before {@code upTo}, and return the number of copied doc IDs. At most {@code
    /// docs.length} doc IDs are copied, so callers must call this method repeatedly in order to
    /// consume all doc IDs below {@code upTo}. Upon return, this iterator is positioned on the first
    /// doc ID that has not been copied.
    ///
    /// <p>A return value of {@code 0} means that this iterator has no doc ID left below {@code upTo}.
    /// Implementations must never return {@code 0} while doc IDs below {@code upTo} remain.
    ///
    /// <p>This should behave exactly as if implemented as below, which is the default implementation:
    ///
    /// <pre><code class="language-java">
    /// int size = 0;
    /// for (int doc = docID(); doc &lt; upTo &amp;&amp; size &lt; docs.length; doc = nextDoc()) {
    ///   docs[size++] = doc;
    /// }
    /// return size;
    /// </code></pre>
    ///
    /// <p><b>Note</b>: The given array must not be empty. Behaviour is undefined if this iterator is
    /// unpositioned.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public virtual int IntoArray(int upTo, int[] docs)
    {
        int size = 0;
        for (int doc = DocID(); doc < upTo && size < docs.Length; doc = NextDoc())
        {
            docs[size++] = doc;
        }

        return size;
    }

    /// <summary>
    /// Returns the end of the run of consecutive doc IDs that match this {@link DocIdSetIterator} and
    /// that contains the current {@link #docID()}, that is: one plus the last doc ID of the run.
    /// 
    /// <ol>
    ///   <li>The returned doc is greater than {@link #docID()}.
    ///   <li>All docs in range {@code [docID(), docIDRunEnd())} match this iterator.
    ///   <li>The current position of this iterator is not affected by calling {@link #docIDRunEnd()}.
    /// </ol>
    /// 
    /// <p><b>Note</b>: It is illegal to call this method when the iterator is exhausted or not
    /// positioned.
    /// 
    /// <p>The default implementation assumes runs of a single doc ID and returns {@link #docID()}) +
    /// 1.
    /// </summary>
    public virtual int DocIDRunEnd()
    {
        return DocID() + 1;
    }
}