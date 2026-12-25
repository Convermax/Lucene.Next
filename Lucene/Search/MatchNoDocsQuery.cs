using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// A query that matches no documents.
/// </summary>
public class MatchNoDocsQuery : Query
{
    private readonly string reason;
    /// <summary>
    /// A singleton instance with a blank reason
    /// </summary>
    /// <seealso cref="MatchNoDocsQuery"/>
    public static readonly MatchNoDocsQuery Instance = new MatchNoDocsQuery();
    private MatchNoDocsQuery() : this("")
    {
    }

    /// <summary>
    /// <para>
    /// Provides a reason explaining why this query was used.
    /// </para>
    /// <para>
    /// NOTE: All instances of this class are equal, even if they were constructed with distinct
    /// reasons.
    /// </para>
    /// </summary>
    public MatchNoDocsQuery(string reason)
    {
        this.reason = reason;
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousWeight(this, this);
    }

    private sealed class AnonymousWeight : Weight
    {
        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            return Explanation.NoMatch(this.pclass.reason);
        }

        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            return null;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override int Count(LeafReaderContext context)
        {
            return 0;
        }

        private readonly MatchNoDocsQuery pclass;
        public AnonymousWeight(Query query, MatchNoDocsQuery pclass) : base(query)
        {
            this.pclass = pclass;
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public override string ToString(string field)
    {
        return "MatchNoDocsQuery(\"" + reason + "\")";
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o);
    }

    public override int GetHashCode()
    {
        return ClassHash;
    }
}
