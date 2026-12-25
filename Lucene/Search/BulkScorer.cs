using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// This class is used to score a range of documents at once, and is returned by <see cref="Weight.GetBulkScorer"/>. Only queries that have a more optimized means of scoring across a range of
/// documents need to override this. Otherwise, a default implementation is wrapped around the <see cref="Scorer"/> returned by <see cref="Weight.GetScorer"/>.
/// </summary>
public abstract class BulkScorer
{
    /// <summary>
    /// <para>
    /// Collects matching documents in a range and return an estimation of the next matching document
    /// which is on or after <c>max</c>.
    /// </para>
    /// <para>
    /// The return value must be:
    /// </para>
    /// <list type="bullet">
    /// <item><description>&gt;= <c>max</c>,</description></item>
    /// <item><description><see cref="DocIdSetIterator.NoMoreDocs"/> if there are no more matches,</description></item>
    /// <item><description>&lt;= the first matching document that is &gt;= <c>max</c> otherwise.</description></item>
    /// </list>
    /// <para>
    /// <c>min</c> is the minimum document to be considered for matching. All documents strictly
    /// before this value must be ignored.
    /// </para>
    /// <para>
    /// This method may be called several times on the same bulk scorer with increasing ranges of
    /// doc IDs, where <c>min</c> is greater than or equal to the <c>max</c> of the previous call.
    /// Implementations must keep their position between calls instead of scoring from the start, like
    /// the example below does.
    /// </para>
    /// <para>
    /// Although <c>max</c> would be a legal return value for this method, higher values might help
    /// callers skip more efficiently over non-matching portions of the docID space.
    /// </para>
    /// <para>
    /// For instance, a <see cref="Scorer"/>-based implementation could look like below:
    /// </para>
    /// <code>
    /// private final Scorer scorer; // set via constructor
    ///
    /// public int score(LeafCollector collector, Bits acceptDocs, int min, int max) throws IOException {
    ///   collector.setScorer(scorer);
    ///   int doc = scorer.docID();
    ///   if (doc &lt; min) {
    ///     doc = scorer.advance(min);
    ///   }
    ///   while (doc &lt; max) {
    ///     if (acceptDocs == null || acceptDocs.get(doc)) {
    ///       collector.collect(doc);
    ///     }
    ///     doc = scorer.nextDoc();
    ///   }
    ///   return doc;
    /// }
    /// </code>
    /// </summary>
    /// <param name="collector">The collector to which all matching documents are passed.</param>
    /// <param name="acceptDocs"><see cref="IBits"/> that represents the allowed documents to match, or <c>null</c>
    ///     if they are all allowed to match.</param>
    /// <param name="min">Score starting at, including, this document</param>
    /// <param name="max">Score up to, but not including, this doc</param>
    /// <returns>an under-estimation of the next matching doc after max</returns>
    public abstract int Score(ILeafCollector collector, IBits acceptDocs, int min, int max);
    /// <summary>
    /// Same as <see cref="DocIdSetIterator.Cost"/> for bulk scorers.
    /// </summary>
    public abstract long Cost { get; }
}
