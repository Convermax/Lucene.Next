using Lucene.Index;

namespace Lucene.Search.Suggest.Documents;

/// <summary>
/// <para>
/// Adds document suggest capabilities to IndexSearcher. Any <see cref="CompletionQuery"/> can be used to
/// suggest documents.
/// </para>
/// <para>
/// Use <see cref="PrefixCompletionQuery"/> for analyzed prefix queries, <see cref="RegexCompletionQuery"/>
/// for regular expression prefix queries, <see cref="FuzzyCompletionQuery"/> for analyzed prefix with typo
/// tolerance and <see cref="ContextQuery"/> to boost and/or filter suggestions by contexts
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SuggestIndexSearcher : IndexSearcher
{
    // NOTE: we do not accept an ExecutorService here, because at least the dedup
    // logic in TopSuggestDocsCollector/NRTSuggester would not be thread safe (and maybe other things)

    /// <summary>
    /// Creates a searcher with document suggest capabilities for <c>reader</c>.
    /// </summary>
    public SuggestIndexSearcher(IndexReader reader) : base(reader)
    {
    }

    /// <summary>
    /// Returns top <c>n</c> completion hits for <c>query</c>
    /// </summary>
    public virtual TopSuggestDocs Suggest(CompletionQuery query, int n, bool skipDuplicates)
    {
        TopSuggestDocsCollector collector = new TopSuggestDocsCollector(n, skipDuplicates);
        Suggest(query, collector);
        return collector.Get();
    }

    /// <summary>
    /// <para>
    /// Lower-level suggest API. Collects completion hits through <c>collector</c> for <c>query</c>.
    /// </para>
    /// <para>
    /// <see cref="TopSuggestDocsCollector.Collect(int, string, string, float)"/> is called
    /// for every matching completion hit.
    /// </para>
    /// </summary>
    public virtual void Suggest(CompletionQuery query, TopSuggestDocsCollector collector)
    {
        // TODO use IndexSearcher.rewrite instead
        // have to implement equals() and hashCode() in CompletionQuery and co
        query = (CompletionQuery)query.Rewrite(this);
        Weight weight = query.CreateWeight(this, collector.ScoreMode, 1F);
        foreach (LeafReaderContext context in IndexReader.Leaves)
        {
            BulkScorer scorer = weight.GetBulkScorer(context);
            if (scorer != null)
            {
                ILeafCollector leafCollector = null;
                try
                {
                    leafCollector = collector.GetLeafCollector(context);
                    scorer.Score(leafCollector, context.Reader.LiveDocs, 0, DocIdSetIterator.NoMoreDocs);
                }
                catch (CollectionTerminatedException)
                {
                    // collection was terminated prematurely
                    // continue with the following leaf
                }

                if (leafCollector != null)
                {
                    leafCollector.Finish();
                }
            }
        }
    }
}
