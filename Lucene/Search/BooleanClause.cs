namespace Lucene.Search;

/// <summary>
/// A clause in a BooleanQuery.
/// </summary>
public record BooleanClause(Query query, Occur occur) : ValidatedRecord
{
    /// <summary>
    /// Constructs a BooleanClause.
    /// </summary>
    protected override void Validate()
    {
        Objects.RequireNonNull(query, "Query must not be null");
        Objects.RequireNonNull(occur, "Occur must not be null");
    }

    public virtual bool IsProhibited()
    {
        return Occur.MustNot == occur;
    }

    public virtual bool IsRequired()
    {
        return occur == Occur.Must || occur == Occur.Filter;
    }

    public virtual bool IsScoring()
    {
        return occur == Occur.Must || occur == Occur.Should;
    }
}

public static class OccurHelper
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
    // Use this operator for clauses that <i>must</i> appear in the matching documents.
    // /**
    //  * Use this operator for clauses that <i>must</i> appear in the matching documents.
    //  */
    // MUST {
    //
    //     @Override
    //     public String toString() {
    //         return "+";
    //     }
    // }
    //
    /// <summary>
    /// Use this operator for clauses that <i>must</i> appear in the matching documents.
    /// </summary>
    Must,
    // Like {@link #MUST} except that these clauses do not participate in scoring.
    // /**
    //  * Like {@link #MUST} except that these clauses do not participate in scoring.
    //  */
    // FILTER {
    //
    //     @Override
    //     public String toString() {
    //         return "#";
    //     }
    // }
    //
    /// <summary>
    /// Like <see cref="Must"/> except that these clauses do not participate in scoring.
    /// </summary>
    Filter,
    // Use this operator for clauses that <i>should</i> appear in the matching documents. For a
    // BooleanQuery with no <code>MUST</code> clauses one or more <code>SHOULD</code> clauses must
    // match a document for the BooleanQuery to match.
    // <remarks>@seeBooleanQuery.Builder#setMinimumNumberShouldMatch</remarks>
    // /**
    //  * Use this operator for clauses that <i>should</i> appear in the matching documents. For a
    //  * BooleanQuery with no <code>MUST</code> clauses one or more <code>SHOULD</code> clauses must
    //  * match a document for the BooleanQuery to match.
    //  *
    //  * @see BooleanQuery.Builder#setMinimumNumberShouldMatch
    //  */
    // SHOULD {
    //
    //     @Override
    //     public String toString() {
    //         return "";
    //     }
    // }
    //
    /// <summary>
    /// Use this operator for clauses that <i>should</i> appear in the matching documents. For a
    /// BooleanQuery with no <c>MUST</c> clauses one or more <c>SHOULD</c> clauses must
    /// match a document for the BooleanQuery to match.
    /// </summary>
    /// <seealso cref="Lucene.Search.BooleanQuery.Builder.SetMinimumNumberShouldMatch"/>
    Should,
    // Use this operator for clauses that <i>must not</i> appear in the matching documents. Note
    // that it is not possible to search for queries that only consist of a <code>MustNot</code>
    // clause. These clauses do not contribute to the score of documents.
    // /**
    //  * Use this operator for clauses that <i>must not</i> appear in the matching documents. Note
    //  * that it is not possible to search for queries that only consist of a <code>MustNot</code>
    //  * clause. These clauses do not contribute to the score of documents.
    //  */
    // MustNot {
    //
    //     @Override
    //     public String toString() {
    //         return "-";
    //     }
    // }
    //
    /// <summary>
    /// Use this operator for clauses that <i>must not</i> appear in the matching documents. Note
    /// that it is not possible to search for queries that only consist of a <c>MustNot</c>
    /// clause. These clauses do not contribute to the score of documents.
    /// </summary>
    MustNot
}
