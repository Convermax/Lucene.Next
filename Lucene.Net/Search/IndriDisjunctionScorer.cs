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

namespace Org.Apache.Lucene.Search;
public abstract class IndriDisjunctionScorer : IndriScorer
{
    private readonly IList<Scorer> subScorersList;
    private readonly DisiPriorityQueue subScorers;
    private readonly DocIdSetIterator approximation;
    protected IndriDisjunctionScorer(IList<Scorer> subScorersList, ScoreMode scoreMode, float boost) : base(boost)
    {
        this.subScorersList = subScorersList;
        this.subScorers = new DisiPriorityQueue(subScorersList.Count);
        foreach (Scorer scorer in subScorersList)
        {
            DisiWrapper w = new DisiWrapper(scorer);
            this.subScorers.Add(w);
        }

        this.approximation = new DisjunctionDISIApproximation(this.subScorers);
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return approximation;
    }

    public override float GetMaxScore(int upTo)
    {
        return 0;
    }

    public virtual IList<Scorer> GetSubMatches()
    {
        return subScorersList;
    }

    internal abstract float Score(IList<Scorer> subScorers);
    public abstract float SmoothingScore(IList<Scorer> subScorers, int docId);
    public override float Score()
    {
        return Score(GetSubMatches());
    }

    public override float SmoothingScore(int docId)
    {
        return SmoothingScore(GetSubMatches(), docId);
    }

    public override int DocID()
    {
        return subScorers.Top().doc;
    }
}