using Lucene.Index;

namespace Lucene.Search;

public sealed class ReadAheadMatchAllDocsQuery : Query
{
    /// <summary>
    /// Sole constructor
    /// </summary>
    public ReadAheadMatchAllDocsQuery()
    {
    }

    public override string ToString(string field)
    {
        return "ReadAheadMatchAllDocsQuery";
    }

    public override void Visit(QueryVisitor visitor)
    {
    }

    public override bool Equals(Query obj)
    {
        return SameClassAs(obj);
    }

    public override int GetHashCode()
    {
        return ClassHash();
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        return new AnonymousConstantScoreWeight(this, boost, scoreMode);
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        public override Scorer Get(long leadCost)
        {
            return new ConstantScoreScorer(score, scoreMode, DocIdSetIterator.All(context.Reader().MaxDoc()));
        }

        public override BulkScorer BulkScorer()
        {
            IList<DocIdSetIterator> clauses = Collections.SingletonList(DocIdSetIterator.All(context.Reader().MaxDoc()));
            return new DenseConjunctionBulkScorer(clauses, Collections.EmptyList<TwoPhaseIterator>(), context.Reader().MaxDoc(), score);
        }

        public override long Cost()
        {
            return context.Reader().MaxDoc();
        }

        private readonly LeafReaderContext context;
        private readonly ScoreMode scoreMode;
        private readonly float score;
        public AnonymousScorerSupplier(LeafReaderContext context, ScoreMode scoreMode, float score)
        {
            this.context = context;
            this.scoreMode = scoreMode;
            this.score = score;
        }
    }

    private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
    {
        private readonly ScoreMode scoreMode;

        public AnonymousConstantScoreWeight(Query query, float score, ScoreMode scoreMode) : base(query, score)
        {
            this.scoreMode = scoreMode;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            // Don't use ConstantScoreScoreSupplier, which only uses DenseConjunctionBulkScorer on
            // large-ish segments.
            return new AnonymousScorerSupplier(context, scoreMode, Score());
        }
    }
}
