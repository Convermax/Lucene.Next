using Lucene.Index;

namespace Lucene.Search;

public sealed class MatchAllDocsQuery : Query
{
    /// <summary>
    /// A singleton instance
    /// </summary>
    public static readonly MatchAllDocsQuery INSTANCE = new MatchAllDocsQuery();
    private MatchAllDocsQuery() : base()
    {
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost, scoreMode);
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        public override string ToString()
        {
            return "weight(" + this + ")";
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            return ConstantScoreScorerSupplier.MatchAll(Score(), scoreMode, context.Reader().MaxDoc());
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override int Count(LeafReaderContext context)
        {
            return context.Reader().NumDocs();
        }

        private readonly Lucene.Search.Query query;
        private readonly float boost;
        private readonly ScoreMode scoreMode;
        public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, ScoreMode scoreMode) : base(query, boost)
        {
            this.boost = boost;
            this.scoreMode = scoreMode;
        }
    }

    public override string ToString(string field)
    {
        return "*:*";
    }

    public override bool Equals(Query o)
    {
        return SameClassAs(o);
    }

    public override int GetHashCode()
    {
        return ClassHash();
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }
}
