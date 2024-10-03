using Lucene.Index;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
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
            Weight w = searcher.CreateWeight(c.query, scoreMode, 1.0F);
            weights.Add(w);
        }
    }

    private Scorer GetScorer(LeafReaderContext context)
    {
        IList<Scorer> subScorers = new List<Scorer>();
        foreach (Weight w in weights)
        {
            Scorer weightscorer = w.Scorer(context);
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
        IEnumerator<BooleanClause> cIter = query.GetEnumerator();
        for (IEnumerator<Weight> wIter = weights.GetEnumerator(); wIter.HasNext();)
        {
            Weight w = wIter.Next();
            BooleanClause c = cIter.Next();
            Explanation e = w.Explain(context, doc);
            if (e.IsMatch())
            {
                subs.Add(e);
            }
            else if (c.IsRequired())
            {
                subs.Add(Explanation.NoMatch("no match on required clause (" + c.query.ToString() + ")", e));
                fail = true;
            }
        }

        if (fail)
        {
            return Explanation.NoMatch("Failure to meet condition(s) of required/prohibited clause(s)", subs);
        }
        else
        {
            Scorer scorer = Scorer(context);
            if (scorer != null)
            {
                int advanced = scorer.GetEnumerator().Advance(doc);
                if (!(advanced == doc))
                    Debug.Fail("advanced==doc");
                return Explanation.Match(scorer.Score(), "sum of:", subs);
            }
            else
            {
                return Explanation.NoMatch("Failure to meet condition(s) of required/prohibited clause(s)", subs);
            }
        }
    }

    public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
    {
        var scorer = GetScorer(context);
        if (scorer == null)
        {
            return null;
        }

        return new DefaultScorerSupplier(scorer);
    }
}