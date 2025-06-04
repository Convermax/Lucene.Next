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
internal sealed class DisjunctionScoreBlockBoundaryPropagator
{
    private static readonly IComparer<Scorer> MAX_SCORE_COMPARATOR = Comparator.Comparing(((Scorer s) =>
    {
        try
        {
            return s.GetMaxScore(DocIdSetIterator.NO_MORE_DOCS);
        }
        catch (System.IO.IOException e)
        {
            throw new Exception(nameof(IOException), e);
        }
    })).ThenComparing(WrapperUtils.Create<Scorer>((Scorer s) => s.GetEnumerator().Cost()));
    private readonly Scorer[] scorers;
    private readonly float[] maxScores;
    private int leadIndex = 0;
    internal DisjunctionScoreBlockBoundaryPropagator(ICollection<Scorer> scorers)
    {
        this.scorers = scorers.ToArray();
        foreach (Scorer scorer in this.scorers)
        {
            scorer.AdvanceShallow(0);
        }

        DummyArrays.Sort(this.scorers, MAX_SCORE_COMPARATOR);
        maxScores = new float[this.scorers.Length];
        for (int i = 0; i < this.scorers.Length; ++i)
        {
            maxScores[i] = this.scorers[i].GetMaxScore(DocIdSetIterator.NO_MORE_DOCS);
        }
    }

    /// <summary>
    /// See {@link Scorer#advanceShallow(int)}.
    /// </summary>
    internal int AdvanceShallow(int target)
    {
        // For scorers that are below the lead index, just propagate.
        for (int i = 0; i < leadIndex; ++i)
        {
            Scorer s = scorers[i];
            if (s.DocID() < target)
            {
                s.AdvanceShallow(target);
            }
        }

        // For scorers above the lead index, we take the minimum
        // boundary.
        Scorer leadScorer = scorers[leadIndex];
        int upTo = leadScorer.AdvanceShallow(Math.Max(leadScorer.DocID(), target));
        for (int i = leadIndex + 1; i < scorers.Length; ++i)
        {
            Scorer scorer = scorers[i];
            if (scorer.DocID() <= target)
            {
                upTo = Math.Min(scorer.AdvanceShallow(target), upTo);
            }
        }

        // If the maximum scoring clauses are beyond `target`, then we use their
        // docID as a boundary. It helps not consider them when computing the
        // maximum score and get a lower score upper bound.
        for (int i = scorers.Length - 1; i > leadIndex; --i)
        {
            Scorer scorer = scorers[i];
            if (scorer.DocID() > target)
            {
                upTo = Math.Min(upTo, scorer.DocID() - 1);
            }
            else
            {
                break;
            }
        }

        return upTo;
    }

    /// <summary>
    /// Set the minimum competitive score to filter out clauses that score less than this threshold.
    /// </summary>
    /// <remarks>@seeScorer#setMinCompetitiveScore</remarks>
    internal void SetMinCompetitiveScore(float minScore)
    {
        // Update the lead index if necessary
        while (leadIndex < maxScores.Length - 1 && minScore > maxScores[leadIndex])
        {
            leadIndex++;
        }
    }
}