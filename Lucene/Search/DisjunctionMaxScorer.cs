using Lucene.Util;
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
internal sealed class DisjunctionMaxScorer : DisjunctionScorer
{
    private readonly IList<Scorer> subScorers;
    /* Multiplier applied to non-maximum-scoring subqueries for a document as they are summed into the result. */
    private readonly float tieBreakerMultiplier;
    private readonly DisjunctionScoreBlockBoundaryPropagator disjunctionBlockPropagator;
    /// <summary>
    /// Creates a new instance of DisjunctionMaxScorer
    /// </summary>
    /// <param name = "tieBreakerMultiplier">Multiplier applied to non-maximum-scoring subqueries for a document
    ///     as they are summed into the result.</param>
    /// <param name = "subScorers">The sub scorers this Scorer should iterate on</param>
    internal DisjunctionMaxScorer(float tieBreakerMultiplier, IList<Scorer> subScorers, ScoreMode scoreMode, long leadCost) : base(subScorers, scoreMode, leadCost)
    {
        this.subScorers = subScorers;
        this.tieBreakerMultiplier = tieBreakerMultiplier;
        if (tieBreakerMultiplier < 0 || tieBreakerMultiplier > 1)
        {
            throw new ArgumentException("tieBreakerMultiplier must be in [0, 1]");
        }

        if (scoreMode == ScoreMode.TOP_SCORES)
        {
            this.disjunctionBlockPropagator = new DisjunctionScoreBlockBoundaryPropagator(subScorers);
        }
        else
        {
            this.disjunctionBlockPropagator = null;
        }
    }

    protected override float Score(DisiWrapper topList)
    {
        float scoreMax = 0;
        double otherScoreSum = 0;
        for (DisiWrapper w = topList; w != null; w = w.next)
        {
            float subScore = w.scorable.Score();
            if (subScore >= scoreMax)
            {
                otherScoreSum += scoreMax;
                scoreMax = subScore;
            }
            else
            {
                otherScoreSum += subScore;
            }
        }

        return (float)((scoreMax + otherScoreSum * tieBreakerMultiplier));
    }

    public override int AdvanceShallow(int target)
    {
        if (disjunctionBlockPropagator != null)
        {
            return disjunctionBlockPropagator.AdvanceShallow(target);
        }

        return base.AdvanceShallow(target);
    }

    public override float GetMaxScore(int upTo)
    {
        float scoreMax = 0;
        double otherScoreSum = 0;
        foreach (Scorer scorer in subScorers)
        {
            if (scorer.DocID() <= upTo)
            {
                float subScore = scorer.GetMaxScore(upTo);
                if (subScore >= scoreMax)
                {
                    otherScoreSum += scoreMax;
                    scoreMax = subScore;
                }
                else
                {
                    otherScoreSum += subScore;
                }
            }
        }

        if (tieBreakerMultiplier == 0)
        {
            return scoreMax;
        }
        else
        {
            // The error of sums depends on the order in which values are summed up. In
            // order to avoid this issue, we compute an upper bound of the value that
            // the sum may take. If the max relative error is b, then it means that two
            // sums are always within 2*b of each other.
            otherScoreSum *= (1 + 2 * MathUtil.SumRelativeErrorBound(subScorers.Count - 1));
            return (float)((scoreMax + otherScoreSum * tieBreakerMultiplier));
        }
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        if (disjunctionBlockPropagator != null)
        {
            disjunctionBlockPropagator.SetMinCompetitiveScore(minScore);
        }

        if (tieBreakerMultiplier == 0)
        {
            // TODO: we could even remove some scorers from the priority queue?
            foreach (Scorer scorer in subScorers)
            {
                scorer.SetMinCompetitiveScore(minScore);
            }
        }
    }
}