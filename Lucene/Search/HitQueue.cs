using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// Expert: Priority queue containing hit docs
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class HitQueue : PriorityQueue<ScoreDoc>
{
    /// <summary>
    /// <para>
    /// Creates a new instance with <c>size</c> elements. If <c>prePopulate</c> is set to
    /// true, the queue will pre-populate itself with sentinel objects and set its <c>Size()</c> to
    /// <c>size</c>. In that case, you should not rely on <c>Size()</c> to get the number of
    /// actual elements that were added to the queue, but keep track yourself.<br/>
    /// <b>NOTE:</b> in case <c>prePopulate</c> is true, you should pop elements from the queue
    /// using the following code example:
    /// </para>
    /// <code>
    /// PriorityQueue&lt;ScoreDoc&gt; pq = new HitQueue(10, true); // pre-populate.
    /// ScoreDoc top = pq.top();
    ///
    /// // Add/Update one element.
    /// top.score = 1.0f;
    /// top.doc = 0;
    /// top = (ScoreDoc) pq.updateTop();
    /// int totalHits = 1;
    ///
    /// // Now pop only the elements that were *truly* inserted.
    /// // First, pop all the sentinel elements (there are pq.size() - totalHits).
    /// for (int i = pq.size() - totalHits; i &gt; 0; i--) pq.pop();
    ///
    /// // Now pop the truly added elements.
    /// ScoreDoc[] results = new ScoreDoc[totalHits];
    /// for (int i = totalHits - 1; i &gt;= 0; i--) {
    ///   results[i] = (ScoreDoc) pq.pop();
    /// }
    /// </code>
    /// <para>
    /// <b>NOTE</b>: This class pre-allocate a full array of length <c>size</c>.
    /// </para>
    /// </summary>
    /// <param name="size">the requested size of this queue.</param>
    /// <param name="prePopulate">specifies whether to pre-populate the queue with sentinel values.</param>
    public HitQueue(int size, bool prePopulate) : base(size, HitQueue.LessThan, prePopulate ? new Func<ScoreDoc>(() =>
    {
        // Always set the doc Id to MAX_VALUE so that it won't be favored by
        // lessThan. This generally should not happen since if score is not NEG_INF,
        // TopScoreDocCollector will always add the object to the queue.
        return new ScoreDoc(int.MaxValue, float.NegativeInfinity);
    }) : new Func<ScoreDoc>(() => null))
    {
    }

    private static bool LessThan(ScoreDoc hitA, ScoreDoc hitB)
    {
        int cmp = FloatUtils.Compare(hitA.score, hitB.score);
        if (cmp == 0)
        {
            return hitA.doc > hitB.doc;
        }

        return cmp < 0;
    }
}
