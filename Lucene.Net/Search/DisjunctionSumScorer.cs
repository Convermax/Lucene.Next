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
internal sealed class DisjunctionSumScorer : DisjunctionScorer
{
    private readonly IList<Scorer> scorers;
    /// <summary>
    /// Construct a <code>DisjunctionScorer</code>.
    /// </summary>
    /// <param name = "subScorers">Array of at least two subscorers.</param>
    internal DisjunctionSumScorer(IList<Scorer> subScorers, ScoreMode scoreMode, long leadCost) : base(subScorers, scoreMode, leadCost)
    {
        this.scorers = subScorers;
    }

    protected override float Score(DisiWrapper topList)
    {
        double score = 0;
        for (DisiWrapper w = topList; w != null; w = w.next)
        {
            score += w.scorable.Score();
        }

        return (float)(score);
    }

    public override int AdvanceShallow(int target)
    {
        int min = DocIdSetIterator.NO_MORE_DOCS;
        foreach (Scorer scorer in scorers)
        {
            if (scorer.DocID() <= target)
            {
                min = Math.Min(min, scorer.AdvanceShallow(target));
            }
        }

        return min;
    }

    public override float GetMaxScore(int upTo)
    {
        double maxScore = 0;
        foreach (Scorer scorer in scorers)
        {
            if (scorer.DocID() <= upTo)
            {
                maxScore += scorer.GetMaxScore(upTo);
            }
        }

        return (float)(MathUtil.SumUpperBound(maxScore, scorers.Count));
    }
}