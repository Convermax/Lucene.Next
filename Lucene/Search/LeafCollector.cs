namespace Lucene.Search;

/// <summary>
/// <para>
/// Collector decouples the score from the collected doc: the score computation is skipped entirely
/// if it's not needed. Collectors that do need the score should implement the <c>SetScorer</c>
/// method, to hold onto the passed <see cref="Scorer"/> instance, and call <c>Scorer.Score()</c> within
/// the collect method to compute the current hit's score. If your collector may request the score
/// for a single hit multiple times, you should use <see cref="ScoreCachingWrappingScorer"/>.
/// </para>
/// <para>
/// <b>NOTE:</b> The doc that is passed to the collect method is relative to the current reader.
/// If your collector needs to resolve this to the docID space of the Multi*Reader, you must re-base
/// it by recording the docBase from the most recent setNextReader call. Here's a simple example
/// showing how to collect docIDs into a BitSet:
/// </para>
/// <code>
/// IndexSearcher searcher = new IndexSearcher(indexReader);
/// final BitSet bits = new BitSet(indexReader.maxDoc());
/// searcher.search(query, new Collector() {
///
///   public LeafCollector getLeafCollector(LeafReaderContext context)
///       throws IOException {
///     final int docBase = context.docBase;
///     return new LeafCollector() {
///
///       &lt;em&gt;// ignore scorer&lt;/em&gt;
///       public void setScorer(Scorer scorer) throws IOException {
///       }
///
///       public void collect(int doc) throws IOException {
///         bits.set(docBase + doc);
///       }
///
///     };
///   }
///
/// });
/// </code>
/// <para>
/// Not all collectors will need to rebase the docID. For example, a collector that simply counts
/// the total number of hits would skip it.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public interface ILeafCollector
{
    /// <summary>
    /// Called before successive calls to <c>Collect(int)</c>. Implementations that need the score of
    /// the current document (passed-in to <c>Collect(int)</c>), should save the passed-in Scorer and
    /// call scorer.score() when needed.
    /// </summary>
    void SetScorer(Scorable scorer);
    /// <summary>
    /// <para>
    /// Called once for every document matching a query, with the unbased document number.
    /// </para>
    /// <para>
    /// Note: The collection of the current segment can be terminated by throwing a <see cref="CollectionTerminatedException"/>. In this case, the last docs of the current <c>lucene.index.LeafReaderContext</c> will be skipped and <see cref="IndexSearcher"/> will
    /// swallow the exception and continue collection with the next leaf.
    /// </para>
    /// <para>
    /// Note: This is called in an inner search loop. For good search performance, implementations
    /// of this method should not call <see cref="Lucene.Index.StoredFields.GetDocument(int)"/> on every hit. Doing so can slow
    /// searches by an order of magnitude or more.
    /// </para>
    /// </summary>
    void Collect(int doc);
    /// <summary>
    /// <para>
    /// Collect a range of doc IDs, between <c>min</c> inclusive and <c>max</c> exclusive. <c>max</c> is guaranteed to be greater than <c>min</c>.
    /// </para>
    /// <para>
    /// Extending this method is typically useful to take advantage of pre-aggregated data exposed
    /// in a <see cref="Lucene.Index.DocValuesSkipper"/>.
    /// </para>
    /// <para>
    /// The default implementation calls <c>Collect(DocIdStream)</c> on a <see cref="DocIdStream"/> that
    /// matches the given range.
    /// </para>
    /// <para>
    /// The position of the <see cref="Scorable"/> set via <c>SetScorer</c> is undefined within this
    /// method. Overrides must not call <see cref="Scorable.Score()"/>, and if the <see cref="Scorable"/> is a
    /// <see cref="Scorer"/>, must not assume <see cref="Scorer.DocID"/> corresponds to any document being
    /// collected. Use <c>Collect(int)</c> if per-document scores are needed.
    /// </para>
    /// </summary>
    /// <remarks>See <c>Collect(int)</c></remarks>
    void CollectRange(int min, int max)
    {
        Collect(new RangeDocIdStream(min, max));
    }

    /// <summary>
    /// <para>
    /// Bulk-collect doc IDs.
    /// </para>
    /// <para>
    /// Note: The provided <see cref="DocIdStream"/> may be reused across calls and should be consumed
    /// immediately.
    /// </para>
    /// <para>
    /// Note: The provided <see cref="DocIdStream"/> typically only holds a small subset of query matches.
    /// This method may be called multiple times per segment.
    /// </para>
    /// <para>
    /// Like <c>Collect(int)</c>, it is guaranteed that doc IDs get collected in order, ie. doc
    /// IDs are collected in order within a <see cref="DocIdStream"/>, and if called twice, all doc IDs from
    /// the second <see cref="DocIdStream"/> will be greater than all doc IDs from the first <see cref="DocIdStream"/>.
    /// </para>
    /// <para>
    /// It is legal for callers to mix calls to <c>Collect(DocIdStream)</c> and <c>Collect(int)</c>.
    /// </para>
    /// <para>
    /// The position of the <see cref="Scorable"/> set via <c>SetScorer</c> is undefined within this
    /// method. Overrides must not call <see cref="Scorable.Score()"/>, and if the <see cref="Scorable"/> is a
    /// <see cref="Scorer"/>, must not assume <see cref="Scorer.DocID"/> corresponds to any document being
    /// collected. Use <c>Collect(int)</c> if per-document scores are needed.
    /// </para>
    /// <para>
    /// The default implementation calls <c>stream.forEach(this::collect)</c>.
    /// </para>
    /// </summary>
    void Collect(DocIdStream stream)
    {
        DefaultCollect(stream);
    }
    void DefaultCollect(DocIdStream stream)
    {
        // Not a lambda: that would look for the class behind the interface at every document. This is bound to its method once.
        stream.ForEach(Collect);
    }

    /// <summary>
    /// <para>
    /// Optionally returns an iterator over competitive documents.
    /// </para>
    /// <para>
    /// Collectors should delegate this method to their comparators if their comparators provide the
    /// skipping functionality over non-competitive docs.
    /// </para>
    /// <para>
    /// The default is to return <c>null</c> which is interpreted as the collector provide any
    /// competitive iterator.
    /// </para>
    /// </summary>
    DocIdSetIterator GetCompetitiveIterator()
    {
        return null;
    }

    /// <summary>
    /// <para>
    /// Hook that gets called once the leaf that is associated with this collector has finished
    /// collecting successfully, including when a <see cref="CollectionTerminatedException"/> is thrown. This
    /// is typically useful to compile data that has been collected on this leaf, e.g. to convert facet
    /// counts on leaf ordinals to facet counts on global ordinals. The default implementation does
    /// nothing.
    /// </para>
    /// <para>
    /// Note: It can be assumed that this method will only be called once per LeafCollector
    /// instance.
    /// </para>
    /// </summary>
    void Finish()
    {
    }
}
