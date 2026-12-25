namespace Lucene.Search;

/// <summary>
/// <para>
/// The abstract base class for queries.
/// </para>
/// <para>
/// Instantiable subclasses are:
/// </para>
/// <list type="bullet">
/// <item><description><see cref="TermQuery"/></description></item>
/// <item><description><see cref="BooleanQuery"/></description></item>
/// <item><description><see cref="WildcardQuery"/></description></item>
/// <item><description><see cref="PhraseQuery"/></description></item>
/// <item><description><see cref="PrefixQuery"/></description></item>
/// <item><description><see cref="MultiPhraseQuery"/></description></item>
/// <item><description><see cref="FuzzyQuery"/></description></item>
/// <item><description><see cref="RegexpQuery"/></description></item>
/// <item><description><see cref="TermRangeQuery"/></description></item>
/// <item><description><see cref="PointRangeQuery"/></description></item>
/// <item><description><see cref="ConstantScoreQuery"/></description></item>
/// <item><description><see cref="DisjunctionMaxQuery"/></description></item>
/// <item><description><see cref="MatchAllDocsQuery"/></description></item>
/// </list>
/// <para>
/// See also additional queries available in the Queries module.
/// </para>
/// </summary>
public abstract class Query : IEquatable<Query>
{
    readonly Type type;
    public Query()
    {
        type = GetType();
        CLASS_NAME_HASH = type.GetName().GetHashCode();
    }

    /// <summary>
    /// Prints a query to a string, with <c>field</c> assumed to be the default field and
    /// omitted.
    /// </summary>
    public abstract string ToString(string field);
    /// <summary>
    /// Prints a query to a string.
    /// </summary>
    public override string ToString()
    {
        return ToString("");
    }

    /// <summary>
    /// <para>
    /// Expert: Constructs an appropriate Weight implementation for this query.
    /// </para>
    /// <para>
    /// Only implemented by primitive queries, which re-write to themselves.
    /// </para>
    /// </summary>
    /// <param name="scoreMode">How the produced scorers will be consumed.</param>
    /// <param name="boost">The boost that is propagated by the parent queries.</param>
    public virtual Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        throw new NotSupportedException("Query " + this + " does not implement createWeight");
    }

    /// <summary>
    /// <para>
    /// Expert: called to re-write queries into primitive queries. For example, a PrefixQuery will be
    /// rewritten into a BooleanQuery that consists of TermQuery instances.
    /// </para>
    /// <para>
    /// Callers are expected to call <c>rewrite</c> multiple times if necessary, until the
    /// rewritten query is the same as the original query.
    /// </para>
    /// <para>
    /// The rewrite process may be able to make use of IndexSearcher's executor and be executed in
    /// parallel if the executor is provided.
    /// </para>
    /// </summary>
    /// <seealso cref="IndexSearcher.Rewrite(Query)"/>
    public virtual Query Rewrite(IndexSearcher indexSearcher)
    {
        return this;
    }

    /// <summary>
    /// Recurse through the query tree, visiting any child queries.
    /// </summary>
    /// <param name = "visitor">a QueryVisitor to be called by each query in the tree</param>
    public abstract void Visit(QueryVisitor visitor);
    /// <summary>
    /// <para>
    /// Override and implement query instance equivalence properly in a subclass. This is required so
    /// that <see cref="IQueryCache"/> works properly.
    /// </para>
    /// <para>
    /// Typically a query will be equal to another only if it's an instance of the same class and
    /// its document-filtering properties are identical to those of the other instance. Utility methods
    /// are provided for certain repetitive code.
    /// </para>
    /// </summary>
    /// <seealso cref="SameClassAs(Query)"/>
    /// <seealso cref="ClassHash()"/>
    public abstract bool Equals(Query obj);
    //intentionally sealed to handle all comparison though Equals(Query obj)
    /// <summary>
    /// <para>
    /// Override and implement query instance equivalence properly in a subclass. This is required so
    /// that <see cref="IQueryCache"/> works properly.
    /// </para>
    /// <para>
    /// Typically a query will be equal to another only if it's an instance of the same class and
    /// its document-filtering properties are identical to those of the other instance. Utility methods
    /// are provided for certain repetitive code.
    /// </para>
    /// </summary>
    /// <seealso cref="SameClassAs(Query)"/>
    /// <seealso cref="ClassHash()"/>
    public sealed override bool Equals(object? obj)
    {
        if (obj is not Query q)
        {
            return false;
        }
        if (ReferenceEquals(q, this))
        {
            return true;
        }
        return Equals(q);
    }

    /// <summary>
    /// Override and implement query hash code properly in a subclass. This is required so that <see cref="IQueryCache"/> works properly.
    /// </summary>
    /// <seealso cref="Equals(object)"/>
    public abstract override int GetHashCode();
    /// <summary>
    /// <para>
    /// Utility method to check whether <c>other</c> is not null and is exactly of the same class
    /// as this object's class.
    /// </para>
    /// <para>
    /// When this method is used in an implementation of <see cref="Equals(object)"/>, consider using
    /// <see cref="ClassHash()"/> in the implementation of <see cref="GetHashCode"/> to differentiate different
    /// class.
    /// </para>
    /// </summary>
    protected bool SameClassAs(Query other)
    {
        return other != null && type.Equals(other.type);
    }

    private readonly int CLASS_NAME_HASH;
    /// <summary>
    /// Provides a constant integer for a given class, derived from the name of the class. The
    /// rationale for not using just <c>Class.GetHashCode()</c> is that classes may be assigned different
    /// hash codes for each execution and we want hashes to be possibly consistent to facilitate
    /// debugging.
    /// </summary>
    protected int ClassHash()
    {
        return CLASS_NAME_HASH;
    }
}
