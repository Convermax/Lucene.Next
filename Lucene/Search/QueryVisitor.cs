using Lucene.Index;
using Lucene.Util.Automaton;

namespace Lucene.Search;

/// <summary>
/// Allows recursion through a query tree
/// </summary>
/// <seealso cref="Query.Visit(QueryVisitor)"/>
public abstract class QueryVisitor
{
    /// <summary>
    /// Called by leaf queries that match on specific terms
    /// </summary>
    /// <param name = "query">the leaf query</param>
    /// <param name = "terms">the terms the query will match on</param>
    public virtual void ConsumeTerms(Query query, params Term[] terms)
    {
    }

    /// <summary>
    /// Called by leaf queries that match on a class of terms
    /// </summary>
    /// <param name = "query">the leaf query</param>
    /// <param name = "field">the field queried against</param>
    /// <param name = "automaton">a supplier for a runnable automaton defining which terms match</param>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual void ConsumeTermsMatching(Query query, string field, Func<ByteRunnable> automaton)
    {
        // default impl for backward compatibility
        VisitLeaf(query);
    }

    /// <summary>
    /// Called by leaf queries that do not match on terms
    /// </summary>
    /// <param name = "query">the query</param>
    public virtual void VisitLeaf(Query query)
    {
    }

    /// <summary>
    /// <para>
    /// Whether or not this field is of interest to the visitor
    /// </para>
    /// <para>
    /// Implement this to avoid collecting terms from heavy queries such as <see cref="TermInSetQuery"/>
    /// that are not running on fields of interest
    /// </para>
    /// </summary>
    public virtual bool AcceptField(string field)
    {
        return true;
    }

    /// <summary>
    /// <para>
    /// Pulls a visitor instance for visiting child clauses of a query
    /// </para>
    /// <para>
    /// The default implementation returns <c>this</c>, unless <c>occur</c> is equal to <see cref="Lucene.Search.BooleanClause.Occur.MUST_NOT"/> in which case it returns <see cref="EMPTY_VISITOR"/>
    /// </para>
    /// </summary>
    /// <param name="occur">the relationship between the parent and its children</param>
    /// <param name="parent">the query visited</param>
    public virtual QueryVisitor GetSubVisitor(BooleanClause.Occur occur, Query parent)
    {
        if (occur == BooleanClause.Occur.MUST_NOT)
        {
            return EMPTY_VISITOR;
        }

        return this;
    }

    /// <summary>
    /// Builds a <c>QueryVisitor</c> instance that collects all terms that may match a query
    /// </summary>
    /// <param name="termSet">a <c>Set</c> to add collected terms to</param>
    public static QueryVisitor TermCollector(HashSet<Term> termSet)
    {
        return new AnonymousQueryVisitor(termSet);
    }

    private sealed class AnonymousQueryVisitor : QueryVisitor
    {
        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            termSet.AddAll(Arrays.AsList(terms));
        }

        private readonly HashSet<Term> termSet;
        public AnonymousQueryVisitor(HashSet<Term> termSet)
        {
            this.termSet = termSet;
        }
    }

    /// <summary>
    /// A QueryVisitor implementation that does nothing
    /// </summary>
    public static readonly QueryVisitor EMPTY_VISITOR = new AnonymousQueryVisitor1();
    private sealed class AnonymousQueryVisitor1 : QueryVisitor
    {
        public override bool AcceptField(string field)
        {
            return false;
        }
    }
}
