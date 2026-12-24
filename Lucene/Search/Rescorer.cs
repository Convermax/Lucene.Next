namespace Lucene.Search;

public abstract class Rescorer
{
    /// <summary>
    /// Rescore an initial first-pass {@link TopDocs}.
    /// </summary>
    /// <param name = "searcher">{@link IndexSearcher} used to produce the first pass topDocs</param>
    /// <param name = "firstPassTopDocs">Hits from the first pass search. It's very important that these hits
    ///     were produced by the provided searcher; otherwise the doc IDs will not match!</param>
    /// <param name = "topN">How many re-scored hits to return</param>
    public abstract TopDocs Rescore(IndexSearcher searcher, TopDocs firstPassTopDocs, int topN);
    /// <summary>
    /// Explains how the score for the specified document was computed.
    /// </summary>
    public abstract Explanation Explain(IndexSearcher searcher, Explanation firstPassExplanation, int docID);
}
