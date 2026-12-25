namespace Lucene.Search;

/// <summary>
/// A clause in a BooleanQuery.
/// </summary>
public record BooleanClause(Query Query, Occur Occur) : ValidatedRecord
{
    /// <summary>
    /// Constructs a BooleanClause.
    /// </summary>
    protected override void Validate()
    {
        Objects.RequireNonNull(Query, "Query must not be null");
        Objects.RequireNonNull(Occur, "Occur must not be null");
    }

    public virtual bool IsProhibited => Occur.MustNot == Occur;

    public virtual bool IsRequired => Occur == Occur.Must || Occur == Occur.Filter;

    public virtual bool IsScoring => Occur == Occur.Must || Occur == Occur.Should;
}

public static class OccurExtensions
{
    public static string Name(this Occur occur)
    {
        switch (occur)
        {
            case Occur.Must:
                return "+";
            case Occur.Filter:
                return "#";
            case Occur.Should:
                return string.Empty;
            case Occur.MustNot:
                return "-";
            default:
                throw new NotImplementedException();
        }
    }
}

/// <summary>
/// Specifies how clauses are to occur in matching documents.
/// </summary>
public enum Occur
{
    /// <summary>
    /// Use this operator for clauses that <i>must</i> appear in the matching documents.
    /// </summary>
    Must,
    /// <summary>
    /// Like <see cref="Must"/> except that these clauses do not participate in scoring.
    /// </summary>
    Filter,
    /// <summary>
    /// Use this operator for clauses that <i>should</i> appear in the matching documents. For a
    /// BooleanQuery with no <c>MUST</c> clauses one or more <c>SHOULD</c> clauses must
    /// match a document for the BooleanQuery to match.
    /// </summary>
    /// <seealso cref="Lucene.Search.BooleanQuery.Builder.SetMinimumNumberShouldMatch"/>
    Should,
    /// <summary>
    /// Use this operator for clauses that <i>must not</i> appear in the matching documents. Note
    /// that it is not possible to search for queries that only consist of a <c>MustNot</c>
    /// clause. These clauses do not contribute to the score of documents.
    /// </summary>
    MustNot
}
