using Lucene.Index;
// javadocs

namespace Lucene.Search;

/// <summary>
/// Factory class used by <see cref="SearcherManager"/> to create new IndexSearchers. The default
/// implementation just creates an IndexSearcher with no custom behavior:
///
/// <code>
///   public IndexSearcher newSearcher(IndexReader r) throws IOException {
///     return new IndexSearcher(r);
///   }
/// </code>
///
/// You can pass your own factory instead if you want custom behavior, such as:
///
/// <list type="bullet">
/// <item><description>Setting a custom scoring model: <c>IndexSearcher.SetSimilarity(Similarity)</c></description></item>
/// <item><description>Parallel per-segment search: <see cref="IndexSearcher.IndexSearcher(IndexReader, TaskScheduler)"/></description></item>
/// <item><description>Return custom subclasses of IndexSearcher (for example that implement distributed scoring)</description></item>
/// <item><description>Run queries to warm your IndexSearcher before it is used. Note: when using near-realtime
///       search you may want to also <c>IndexWriterConfig.SetMergedSegmentWarmer(IndexWriter.IndexReaderWarmer)</c> to warm newly
///       merged segments in the background, outside of the reopen path.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SearcherFactory
{
    /// <summary>
    /// Returns a new IndexSearcher over the given reader.
    /// </summary>
    /// <param name="reader">the reader to create a new searcher for</param>
    /// <param name="previousReader">the reader previously used to create a new searcher. This can be <c>null</c> if unknown or if the given reader is the initially opened reader. If this
    ///     reader is non-null it can be used to find newly opened segments compared to the new reader
    ///     to warm the searcher up before returning.</param>
    public virtual IndexSearcher NewSearcher(IndexReader reader, IndexReader previousReader)
    {
        return new IndexSearcher(reader);
    }
}
