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
public sealed class ImpactsDISI : FilterDocIdSetIterator
{
    private readonly MaxScoreCache maxScoreCache;
    private float minCompetitiveScore = 0;
    private int upTo = DocIdSetIterator.NO_MORE_DOCS;
    private float maxScore = float.MaxValue;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "in">the iterator, typically an ImpactsEnum</param>
    /// <param name = "maxScoreCache">the cache of maximum scores, typically computed from the same ImpactsEnum</param>
    public ImpactsDISI(DocIdSetIterator @in, MaxScoreCache maxScoreCache) : base(@in)
    {
        this.maxScoreCache = maxScoreCache;
    }

    /// <summary>
    /// Get the {@link MaxScoreCache}.
    /// </summary>
    public MaxScoreCache GetMaxScoreCache()
    {
        return maxScoreCache;
    }

    /// <summary>
    /// Set the minimum competitive score.
    /// </summary>
    /// <remarks>@seeScorer#setMinCompetitiveScore(float)</remarks>
    public void SetMinCompetitiveScore(float minCompetitiveScore)
    {
        if (Asserts.Enabled && !(minCompetitiveScore >= this.minCompetitiveScore))
            throw new InvalidOperationException("minCompetitiveScore>=this.minCompetitiveScore");
        if (minCompetitiveScore > this.minCompetitiveScore)
        {
            this.minCompetitiveScore = minCompetitiveScore;
            // force upTo and maxScore to be recomputed so that we will skip documents
            // if the current block of documents is not competitive - only if the min
            // competitive score actually increased
            upTo = -1;
        }
    }

    private int AdvanceTarget(int target)
    {
        if (target <= upTo)
        {
            // we are still in the current block, which is considered competitive
            // according to impacts, no skipping
            return target;
        }

        upTo = maxScoreCache.AdvanceShallow(target);
        maxScore = maxScoreCache.GetMaxScoreForLevelZero();
        while (true)
        {
            if (Asserts.Enabled && !(upTo >= target))
                throw new InvalidOperationException("upTo>=target");
            if (maxScore >= minCompetitiveScore)
            {
                return target;
            }

            if (upTo == NO_MORE_DOCS)
            {
                return NO_MORE_DOCS;
            }

            int skipUpTo = maxScoreCache.GetSkipUpTo(minCompetitiveScore);
            if (skipUpTo == -1)
            {
                // no further skipping
                target = upTo + 1;
            }
            else if (skipUpTo == NO_MORE_DOCS)
            {
                return NO_MORE_DOCS;
            }
            else
            {
                target = skipUpTo + 1;
            }

            upTo = maxScoreCache.AdvanceShallow(target);
            maxScore = maxScoreCache.GetMaxScoreForLevelZero();
        }
    }

    /// <summary>
    /// If current doc is not competitive, move to a competitive one.
    /// </summary>
    internal void EnsureCompetitive()
    {
        int doc = DocID();
        int advanceTarget = AdvanceTarget(doc);
        if (advanceTarget != doc)
        {
            @in.Advance(advanceTarget);
        }
    }

    public override int Advance(int target)
    {
        return @in.Advance(AdvanceTarget(target));
    }

    public override int NextDoc()
    {
        DocIdSetIterator @in = this.@in;
        if (@in.DocID() < upTo)
        {
            return @in.NextDoc();
        }

        return Advance(@in.DocID() + 1);
    }
}