using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Expert: Common scoring functionality for different types of queries.
/// </para>
/// <para>
/// A <c>Scorer</c> exposes an <c>GetEnumerator()</c> over documents matching a query in
/// increasing order of doc id.
/// </para>
/// </summary>
public abstract class Scorer : Scorable
{
    /// <summary>
    /// Returns the doc ID that is currently being scored.
    /// </summary>
    public abstract int DocID();
    /// <summary>
    /// <para>
    /// Return a <see cref="DocIdSetIterator"/> over matching documents.
    /// </para>
    /// <para>
    /// The returned iterator will either be positioned on <c>-1</c> if no documents have been
    /// scored yet, <see cref="DocIdSetIterator.NO_MORE_DOCS"/> if all documents have been scored already, or
    /// the last document id that has been scored otherwise.
    /// </para>
    /// <para>
    /// The returned iterator is a view: calling this method several times will return iterators
    /// that have the same state.
    /// </para>
    /// </summary>
    public abstract DocIdSetIterator GetEnumerator();
    /// <summary>
    /// <para>
    /// Optional method: Return a <see cref="Lucene.Search.TwoPhaseIterator"/> view of this <see cref="Scorer"/>. A return value
    /// of <c>null</c> indicates that two-phase iteration is not supported.
    /// </para>
    /// <para>
    /// Note that the returned <see cref="Lucene.Search.TwoPhaseIterator"/>'s <see cref="Lucene.Search.TwoPhaseIterator.Approximation()">approximation</see> must advance synchronously with the <see cref="GetEnumerator()"/>: advancing the
    /// approximation must advance the iterator and vice-versa.
    /// </para>
    /// <para>
    /// Implementing this method is typically useful on <see cref="Scorer"/>s that have a high
    /// per-document overhead in order to confirm matches.
    /// </para>
    /// <para>
    /// The default implementation returns <c>null</c>.
    /// </para>
    /// </summary>
    public virtual TwoPhaseIterator TwoPhaseIterator()
    {
        return null;
    }

    /// <summary>
    /// Advance to the block of documents that contains <c>target</c> in order to get scoring
    /// information about this block. This method is implicitly called by <see cref="DocIdSetIterator.Advance(int)"/> and <see cref="DocIdSetIterator.NextDoc()"/> on the returned doc ID.
    /// Calling this method doesn't modify the current <see cref="DocIdSetIterator.DocID()"/>. It returns a
    /// number that is greater than or equal to all documents contained in the current block, but less
    /// than any doc IDS of the next block. <c>target</c> must be &gt;= <see cref="DocID()"/> as well as
    /// all targets that have been passed to <see cref="AdvanceShallow(int)"/> so far.
    /// </summary>
    public virtual int AdvanceShallow(int target)
    {
        return DocIdSetIterator.NO_MORE_DOCS;
    }

    /// <summary>
    /// Return the maximum score that documents between the last <c>target</c> that this iterator was
    /// <see cref="AdvanceShallow(int)">shallow-advanced</see> to included and <c>upTo</c> included.
    /// </summary>
    public abstract float GetMaxScore(int upTo);
    /// <summary>
    /// <para>
    /// Return a new batch of doc IDs and scores, starting at the current doc ID, and ending before
    /// <c>upTo</c>. Because it starts on the current doc ID, it is illegal to call this method if the
    /// <see cref="DocID()">current doc ID</see> is <c>-1</c>.
    /// </para>
    /// <para>
    /// An empty return value indicates that there are no postings left between the current doc ID
    /// and <c>upTo</c>.
    /// </para>
    /// <para>
    /// Implementations should ideally fill the buffer with a number of entries comprised between 8
    /// and a couple hundreds, to keep heap requirements contained, while still being large enough to
    /// enable operations on the buffer to auto-vectorize efficiently.
    /// </para>
    /// <para>
    /// The default implementation is provided below:
    /// </para>
    /// <code>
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
    /// </code>
    /// <para>
    /// <b>NOTE</b>: The provided <see cref="DocAndFloatFeatureBuffer"/> should not hold references to
    /// internal data structures.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: In case this <see cref="Scorer"/> exposes a <see cref="TwoPhaseIterator()">TwoPhaseIterator</see>, it should be positioned on a matching document before this method is called.
    /// </para>
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public virtual void NextDocsAndScores(int upTo, IBits liveDocs, DocAndFloatFeatureBuffer buffer)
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
