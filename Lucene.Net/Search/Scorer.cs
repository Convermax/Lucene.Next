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
public abstract class Scorer : Scorable
{
    /// <summary>
    /// Returns the doc ID that is currently being scored.
    /// </summary>
    public abstract int DocID();
    /// <summary>
    /// Return a {@link DocIdSetIterator} over matching documents.
    /// 
    /// <p>The returned iterator will either be positioned on {@code -1} if no documents have been
    /// scored yet, {@link DocIdSetIterator#NO_MORE_DOCS} if all documents have been scored already, or
    /// the last document id that has been scored otherwise.
    /// 
    /// <p>The returned iterator is a view: calling this method several times will return iterators
    /// that have the same state.
    /// </summary>
    public abstract DocIdSetIterator GetEnumerator();
    /// <summary>
    /// Optional method: Return a {@link TwoPhaseIterator} view of this {@link Scorer}. A return value
    /// of {@code null} indicates that two-phase iteration is not supported.
    /// 
    /// <p>Note that the returned {@link TwoPhaseIterator}'s {@link TwoPhaseIterator#approximation()
    /// approximation} must advance synchronously with the {@link #iterator()}: advancing the
    /// approximation must advance the iterator and vice-versa.
    /// 
    /// <p>Implementing this method is typically useful on {@link Scorer}s that have a high
    /// per-document overhead in order to confirm matches.
    /// 
    /// <p>The default implementation returns {@code null}.
    /// </summary>
    public virtual TwoPhaseIterator TwoPhaseIterator()
    {
        return null;
    }

    /// <summary>
    /// Advance to the block of documents that contains {@code target} in order to get scoring
    /// information about this block. This method is implicitly called by {@link
    /// DocIdSetIterator#advance(int)} and {@link DocIdSetIterator#nextDoc()} on the returned doc ID.
    /// Calling this method doesn't modify the current {@link DocIdSetIterator#docID()}. It returns a
    /// number that is greater than or equal to all documents contained in the current block, but less
    /// than any doc IDS of the next block. {@code target} must be &gt;= {@link #docID()} as well as
    /// all targets that have been passed to {@link #advanceShallow(int)} so far.
    /// </summary>
    public virtual int AdvanceShallow(int target)
    {
        return DocIdSetIterator.NO_MORE_DOCS;
    }

    /// <summary>
    /// Return the maximum score that documents between the last {@code target} that this iterator was
    /// {@link #advanceShallow(int) shallow-advanced} to included and {@code upTo} included.
    /// </summary>
    public abstract float GetMaxScore(int upTo);
    /// <summary>
    /// Return a new batch of doc IDs and scores, starting at the current doc ID, and ending before
    /// {@code upTo}. Because it starts on the current doc ID, it is illegal to call this method if the
    /// {@link #docID() current doc ID} is {@code -1}.
    /// 
    /// <p>An empty return value indicates that there are no postings left between the current doc ID
    /// and {@code upTo}.
    /// 
    /// <p>Implementations should ideally fill the buffer with a number of entries comprised between 8
    /// and a couple hundreds, to keep heap requirements contained, while still being large enough to
    /// enable operations on the buffer to auto-vectorize efficiently.
    /// 
    /// <p>The default implementation is provided below:
    /// 
    /// <pre><code class="language-java">
    /// int batchSize = 64; // arbitrary
    /// buffer.growNoCopy(batchSize);
    /// int size = 0;
    /// DocIdSetIterator iterator = iterator();
    /// for (int doc = docID(); doc &lt; upTo &amp; &amp; size &lt; batchSize; doc = iterator.nextDoc()) {
    ///   if (liveDocs == null || liveDocs.get(doc)) {
    ///     buffer.docs[size] = doc;
    ///     buffer.scores[size] = score();
    ///     ++size;
    ///   }
    /// }
    /// buffer.size = size;
    /// </code></pre>
    /// 
    /// <p><b>NOTE</b>: The provided {@link DocAndFloatFeatureBuffer} should not hold references to
    /// internal data structures.
    /// 
    /// <p><b>NOTE</b>: In case this {@link Scorer} exposes a {@link #twoPhaseIterator()
    /// TwoPhaseIterator}, it should be positioned on a matching document before this method is called.
    /// </summary>
    /// <remarks>@lucene.internal</remarks>
    public virtual void NextDocsAndScores(int upTo, Bits liveDocs, DocAndFloatFeatureBuffer buffer)
    {
        // arbitrary
        int batchSize = 64;
        buffer.GrowNoCopy(batchSize);
        int size = 0;
        DocIdSetIterator iterator = GetEnumerator();
        for (int doc = DocID(); doc < upTo && size < batchSize; doc = iterator.NextDoc())
        {
            if (liveDocs == null || liveDocs[doc])
            {
                buffer.docs[size] = doc;
                buffer.features[size] = Score();
                ++size;
            }
        }

        buffer.size = size;
    }
}