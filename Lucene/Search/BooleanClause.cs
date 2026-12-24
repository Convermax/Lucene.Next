namespace Lucene.Search;

/// <summary>
/// A clause in a BooleanQuery.
/// </summary>
public record BooleanClause(Query query, BooleanClause.Occur occur) : ValidatedRecord
{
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
        MUST,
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
        /// Like <see cref="MUST"/> except that these clauses do not participate in scoring.
        /// </summary>
        FILTER,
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
        SHOULD,
        // Use this operator for clauses that <i>must not</i> appear in the matching documents. Note
        // that it is not possible to search for queries that only consist of a <code>MUST_NOT</code>
        // clause. These clauses do not contribute to the score of documents.
         // /**
        //  * Use this operator for clauses that <i>must not</i> appear in the matching documents. Note
        //  * that it is not possible to search for queries that only consist of a <code>MUST_NOT</code>
        //  * clause. These clauses do not contribute to the score of documents.
        //  */
        // MUST_NOT {
        //
        //     @Override
        //     public String toString() {
        //         return "-";
        //     }
        // }
        //
        /// <summary>
        /// Use this operator for clauses that <i>must not</i> appear in the matching documents. Note
        /// that it is not possible to search for queries that only consist of a <c>MUST_NOT</c>
        /// clause. These clauses do not contribute to the score of documents.
        /// </summary>
        MUST_NOT
    }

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
        return Occur.MUST_NOT == occur;
    }

    public virtual bool IsRequired()
    {
        return occur == Occur.MUST || occur == Occur.FILTER;
    }

    public virtual bool IsScoring()
    {
        return occur == Occur.MUST || occur == Occur.SHOULD;
    }
}

public static class OccurHelper
{
    public static string Name(this BooleanClause.Occur occur)
    {
        switch (occur)
        {
            case BooleanClause.Occur.MUST:
                return "+";
            case BooleanClause.Occur.FILTER:
                return "#";
            case BooleanClause.Occur.SHOULD:
                return string.Empty;
            case BooleanClause.Occur.MUST_NOT:
                return "-";
            default:
                throw new NotImplementedException();
        }
    }
}
