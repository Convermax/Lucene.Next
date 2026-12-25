namespace Lucene.Search;

/// <summary>
/// Represents hits returned by <see cref="IndexSearcher.Search(Query, int, Sort)"/>.
/// </summary>
public class TopFieldDocs : TopDocs
{
    /// <summary>
    /// The fields which were used to sort results by.
    /// </summary>
    public SortField[] Fields;
    /// <summary>
    /// Creates one of these objects.
    /// </summary>
    /// <param name = "totalHits">Total number of hits for the query.</param>
    /// <param name = "scoreDocs">The top hits for the query.</param>
    /// <param name = "fields">The sort criteria used to find the top hits.</param>
    public TopFieldDocs(TotalHits totalHits, ScoreDoc[] scoreDocs, SortField[] fields) : base(totalHits, scoreDocs)
    {
        this.Fields = fields;
    }
}
