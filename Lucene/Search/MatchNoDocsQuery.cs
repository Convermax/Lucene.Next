using Lucene.Index;

namespace Lucene.Search;

public class MatchNoDocsQuery : Query
{
    private readonly string reason;
    /// <summary>
    /// A singleton instance with a blank reason
    /// </summary>
    /// <remarks>@see#MatchNoDocsQuery(String)</remarks>
    public static readonly MatchNoDocsQuery INSTANCE = new MatchNoDocsQuery();
    private MatchNoDocsQuery() : this("")
    {
    }

    /// <summary>
    /// Provides a reason explaining why this query was used.
    ///
    /// <p>NOTE: All instances of this class are equal, even if they were constructed with distinct
    /// reasons.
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

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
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

        private readonly Lucene.Search.Query query;
        private readonly MatchNoDocsQuery pclass;
        public AnonymousWeight(Lucene.Search.Query query, MatchNoDocsQuery pclass) : base(query)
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
        return ClassHash();
    }
}
