using Lucene.Index;
// javadocs

namespace Lucene.Search;

public class SearcherFactory
{
    /// <summary>
    /// Returns a new IndexSearcher over the given reader.
    /// </summary>
    /// <param name = "reader">the reader to create a new searcher for</param>
    /// <param name = "previousReader">the reader previously used to create a new searcher. This can be <code>
    ///     null</code> if unknown or if the given reader is the initially opened reader. If this
    ///     reader is non-null it can be used to find newly opened segments compared to the new reader
    ///     to warm the searcher up before returning.</param>
    public virtual IndexSearcher NewSearcher(IndexReader reader, IndexReader previousReader)
    {
        return new IndexSearcher(reader);
    }
}
