using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// The Weight for IndriAndQuery, used to normalize, score and explain these queries.
/// </summary>
public class IndriAndWeight : Weight
{
    private readonly IndriAndQuery query;
    private readonly List<Weight> weights;
    private readonly ScoreMode scoreMode;
    private readonly float boost;
    public IndriAndWeight(IndriAndQuery query, IndexSearcher searcher, ScoreMode scoreMode, float boost) : base(query)
    {
        this.query = query;
        this.boost = boost;
        this.scoreMode = scoreMode;
        weights = new List<Weight>();
        foreach (BooleanClause c in query)
        {
            Weight w = searcher.CreateWeight(c.Query, scoreMode, 1.0F);
            weights.Add(w);
        }
    }

    private Scorer CreateScorer(LeafReaderContext context)
    {
        IList<Scorer> subScorers = new List<Scorer>();
        foreach (Weight w in weights)
        {
            Scorer weightscorer = w.GetScorer(context);
            if (weightscorer != null)
            {
                subScorers.Add(weightscorer);
            }
        }

        if (subScorers.IsEmpty())
        {
            return null;
        }

        Scorer scorer = subScorers[0];
        if (subScorers.Count > 1)
        {
            scorer = new IndriAndScorer(subScorers, scoreMode, boost);
        }

        return scorer;
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        foreach (Weight w in weights)
        {
            if (w.IsCacheable(ctx) == false)
                return false;
        }

        return true;
    }

    public override Explanation Explain(LeafReaderContext context, int doc)
    {
        IList<Explanation> subs = new List<Explanation>();
        bool fail = false;
        var pairs = query.Zip(weights);
        foreach (var pair in pairs)
        {
            Weight w = pair.Second;
            BooleanClause c = pair.First;
            Explanation e = w.Explain(context, doc);
            if (e.IsMatch)
            {
                subs.Add(e);
            }
            else if (c.IsRequired)
            {
                subs.Add(Explanation.NoMatch("no match on required clause (" + c.Query.ToString() + ")", e));
                fail = true;
            }
        }

        if (fail)
        {
            return Explanation.NoMatch("Failure to meet condition(s) of required/prohibited clause(s)", subs);
        }
        else
        {
            Scorer scorer = GetScorer(context);
            if (scorer != null)
            {
                int advanced = scorer.GetIterator().Advance(doc);
                if (Asserts.Enabled && !(advanced == doc))
                    throw new InvalidOperationException("advanced==doc");
                return Explanation.Match(scorer.Score(), "sum of:", subs);
            }
            else
            {
                return Explanation.NoMatch("Failure to meet condition(s) of required/prohibited clause(s)", subs);
            }
        }
    }

    public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
    {
        var scorer = CreateScorer(context);
        if (scorer == null)
        {
            return null;
        }

        return new DefaultScorerSupplier(scorer);
    }
}
