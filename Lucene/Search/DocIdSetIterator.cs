using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// This abstract class defines methods to iterate over a set of non-decreasing doc ids. Note that
/// this class assumes it iterates on doc Ids, and therefore <c>NO_MORE_DOCS</c> is set to <c>NO_MORE_DOCS</c> in order to be used as a sentinel object. Implementations of this class are
/// expected to consider <c>int.MAX_VALUE</c> as an invalid value.
/// </summary>
public abstract class DocIdSetIterator
{
    /// <summary>
    /// An empty <c>DocIdSetIterator</c> instance
    /// </summary>
    public static DocIdSetIterator Empty()
    {
        return new RangeDocIdSetIterator(0, 0);
    }

    /// <summary>
    /// A <see cref="DocIdSetIterator"/> that matches all documents up to <c>maxDoc - 1</c>.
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
    /// A <see cref="DocIdSetIterator"/> that matches a range documents from minDocID (inclusive) to maxDocID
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
    /// When returned by <see cref="NextDoc()"/>, <see cref="Advance(int)"/> and <see cref="DocID()"/> it means there
    /// are no more docs in the iterator.
    /// </summary>
    public const int NO_MORE_DOCS = int.MaxValue;
    /// <summary>
    /// Returns the following:
    ///
    /// <list type="bullet">
    /// <item><description><c>-1</c> if <see cref="NextDoc()"/> or <see cref="Advance(int)"/> were not called yet.</description></item>
    /// <item><description><see cref="NO_MORE_DOCS"/> if the iterator has exhausted.</description></item>
    /// <item><description>Otherwise it should return the doc ID it is currently on.</description></item>
    /// </list>
    /// </summary>
    /// <remarks>Since: 2.9</remarks>
    public abstract int DocID();
    /// <summary>
    /// Advances to the next document in the set and returns the doc it is currently on, or <see cref="NO_MORE_DOCS"/> if there are no more docs in the set.<br/>
    /// <b>NOTE:</b> after the iterator has exhausted you should not call this method, as it may result
    /// in unpredicted behavior.
    /// </summary>
    /// <remarks>Since: 2.9</remarks>
    public abstract int NextDoc();
    /// <summary>
    /// <para>
    /// Advances to the first beyond the current whose document number is greater than or equal to
    /// <i>target</i>, and returns the document number itself. Exhausts the iterator and returns <see cref="NO_MORE_DOCS"/> if <i>target</i> is greater than the highest document number in the set.
    /// </para>
    /// <para>
    /// The behavior of this method is <b>undefined</b> when called with <c>target ≤ current</c>, or after the iterator has exhausted. Both cases may result in unpredicted behavior.
    /// </para>
    /// <para>
    /// When <c>target &gt; current</c> it behaves as if written:
    /// </para>
    /// <code>
    /// int advance(int target) {
    ///   int doc;
    ///   while ((doc = nextDoc()) &lt; target) {
    ///   }
    ///   return doc;
    /// }
    /// </code>
    /// <para>
    /// Some implementations are considerably more efficient than that.
    /// </para>
    /// <para>
    /// <b>NOTE:</b> this method may be called with <see cref="NO_MORE_DOCS"/> for efficiency by some
    /// Scorers. If your implementation cannot efficiently determine that it should exhaust, it is
    /// recommended that you check for that value in each call to this method.
    /// </para>
    /// </summary>
    /// <remarks>Since: 2.9</remarks>
    public abstract int Advance(int target);
    /// <summary>
    /// Slow (linear) implementation of <see cref="Advance"/> relying on <see cref="NextDoc()"/> to advance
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
    /// <para>
    /// Returns the estimated cost of this <see cref="DocIdSetIterator"/>.
    /// </para>
    /// <para>
    /// This is generally an upper bound of the number of documents this iterator might match, but
    /// may be a rough heuristic, hardcoded value, or otherwise completely inaccurate.
    /// </para>
    /// </summary>
    public abstract long Cost();
    /// <summary>
    /// <para>
    /// Load doc IDs into a <see cref="FixedBitSet"/>. This should behave exactly as if implemented as below,
    /// which is the default implementation:
    /// </para>
    /// <code>
    /// for (int doc = docID(); doc &lt; upTo; doc = nextDoc()) {
    ///   bitSet.set(doc - offset);
    /// }
    /// </code>
    /// <para>
    /// <b>Note</b>: <c>offset</c> must be less than or equal to the <see cref="DocID()">current doc ID</see>. Behaviour is undefined if this iterator is unpositioned.
    /// </para>
    /// <para>
    /// <b>Note</b>: It is important not to clear bits from <c>bitSet</c> that may be already set.
    /// </para>
    /// <para>
    /// <b>Note</b>: <c>offset</c> may be negative.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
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
    /// <para>
    /// Copy doc IDs of this iterator into the given array, starting at the current <see cref="DocID()"/>
    /// and stopping before <c>upTo</c>, and return the number of copied doc IDs. At most <c>docs.length</c> doc IDs are copied, so callers must call this method repeatedly in order to
    /// consume all doc IDs below <c>upTo</c>. Upon return, this iterator is positioned on the first
    /// doc ID that has not been copied.
    /// </para>
    /// <para>
    /// A return value of <c>0</c> means that this iterator has no doc ID left below <c>upTo</c>.
    /// Implementations must never return <c>0</c> while doc IDs below <c>upTo</c> remain.
    /// </para>
    /// <para>
    /// This should behave exactly as if implemented as below, which is the default implementation:
    /// </para>
    /// <code>
    /// int size = 0;
    /// for (int doc = docID(); doc &lt; upTo &amp;&amp; size &lt; docs.length; doc = nextDoc()) {
    ///   docs[size++] = doc;
    /// }
    /// return size;
    /// </code>
    /// <para>
    /// <b>Note</b>: The given array must not be empty. Behaviour is undefined if this iterator is
    /// unpositioned.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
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
    /// <para>
    /// Returns the end of the run of consecutive doc IDs that match this <see cref="DocIdSetIterator"/> and
    /// that contains the current <see cref="DocID()"/>, that is: one plus the last doc ID of the run.
    /// </para>
    /// <list type="number">
    /// <item><description>The returned doc is greater than <see cref="DocID()"/>.</description></item>
    /// <item><description>All docs in range <c>[docID(), docIDRunEnd())</c> match this iterator.</description></item>
    /// <item><description>The current position of this iterator is not affected by calling <see cref="DocIDRunEnd()"/>.</description></item>
    /// </list>
    /// <para>
    /// <b>Note</b>: It is illegal to call this method when the iterator is exhausted or not
    /// positioned.
    /// </para>
    /// <para>
    /// The default implementation assumes runs of a single doc ID and returns <see cref="DocID()"/>) +
    /// 1.
    /// </para>
    /// </summary>
    public virtual int DocIDRunEnd()
    {
        return DocID() + 1;
    }
}
