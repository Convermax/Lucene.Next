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
internal class ConjunctionScorer : Scorer
{
    internal readonly DocIdSetIterator disi;
    internal readonly Scorer[] scorers;
    internal readonly ICollection<Scorer> required;
    /// <summary>
    /// Create a new {@link ConjunctionScorer}, note that {@code scorers} must be a subset of {@code
    /// required}.
    /// </summary>
    internal ConjunctionScorer(ICollection<Scorer> required, ICollection<Scorer> scorers)
    {
        if (Asserts.Enabled && !(required.ContainsAll(scorers)))
            throw new InvalidOperationException("required.ContainsAll(scorers)");
        this.disi = ConjunctionUtils.IntersectScorers(required);
        this.scorers = scorers.ToArray();
        this.required = required;
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        return Search.TwoPhaseIterator.Unwrap(disi);
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return disi;
    }

    public override int DocID()
    {
        return disi.DocID();
    }

    public override float Score()
    {
        double sum = 0.0D;
        foreach (Scorer scorer in scorers)
        {
            sum += scorer.Score();
        }

        return (float)(sum);
    }

    public override float GetMaxScore(int upTo)
    {
        double maxScore = 0;
        foreach (Scorer s in scorers)
        {
            if (s.DocID() <= upTo)
            {
                maxScore += s.GetMaxScore(upTo);
            }
        }

        return (float)(maxScore);
    }

    public override int AdvanceShallow(int target)
    {
        if (scorers.Length == 1)
        {
            return scorers[0].AdvanceShallow(target);
        }

        foreach (Scorer scorer in scorers)
        {
            scorer.AdvanceShallow(target);
        }

        return base.AdvanceShallow(target);
    }

    public override void SetMinCompetitiveScore(float minScore)
    {
        // This scorer is only used for TOP_SCORES when there is a single scoring clause
        if (scorers.Length == 1)
        {
            scorers[0].SetMinCompetitiveScore(minScore);
        }
    }

    public override ICollection<ChildScorable> GetChildren()
    {
        List<ChildScorable> children = new List<ChildScorable>();
        foreach (Scorer scorer in required)
        {
            children.Add(new ChildScorable(scorer, "MUST"));
        }

        return children;
    }

    internal sealed class DocsAndFreqs
    {
        internal readonly long cost;
        internal readonly DocIdSetIterator iterator;
        internal int doc = -1;
        internal DocsAndFreqs(DocIdSetIterator iterator)
        {
            this.iterator = iterator;
            this.cost = iterator.Cost();
        }
    }
}