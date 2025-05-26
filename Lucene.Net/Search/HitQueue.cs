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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public sealed class HitQueue : PriorityQueue<ScoreDoc>
{
    /// <summary>
    /// Creates a new instance with <code>size</code> elements. If <code>prePopulate</code> is set to
    /// true, the queue will pre-populate itself with sentinel objects and set its {@link #size()} to
    /// <code>size</code>. In that case, you should not rely on {@link #size()} to get the number of
    /// actual elements that were added to the queue, but keep track yourself.<br>
    /// <b>NOTE:</b> in case <code>prePopulate</code> is true, you should pop elements from the queue
    /// using the following code example:
    /// 
    /// <pre class="prettyprint">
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
    /// </pre>
    /// 
    /// <p><b>NOTE</b>: This class pre-allocate a full array of length <code>size</code>.
    /// </summary>
    /// <param name = "size">the requested size of this queue.</param>
    /// <param name = "prePopulate">specifies whether to pre-populate the queue with sentinel values.</param>
    public HitQueue(int size, bool prePopulate) : base(size, (() =>
    {
        if (prePopulate)
        {
            // Always set the doc Id to MAX_VALUE so that it won't be favored by
            // lessThan. This generally should not happen since if score is not NEG_INF,
            // TopScoreDocCollector will always add the object to the queue.
            return new ScoreDoc(int.MaxValue, Float.NEGATIVE_INFINITY);
        }
        else
        {
            return null;
        }
    }))
    {
    }

    protected override bool LessThan(ScoreDoc hitA, ScoreDoc hitB)
    {
        if (hitA.score == hitB.score)
        {
            return hitA.doc > hitB.doc;
        }
        else
        {
            return hitA.score < hitB.score;
        }
    }
}