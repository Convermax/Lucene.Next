using Lucene.Index;
using Lucene.Internal.Hppc;
using static Lucene.Search.Similarities.Similarity;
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
public sealed class MaxScoreCache
{
    private readonly ImpactsSource impactsSource;
    private readonly BulkSimScorer bulkScorer;
    private readonly float globalMaxScore;
    private float[] maxScoreCache;
    private int[] maxScoreCacheUpTo;
    private float[] spare = FloatArrayList.EMPTY_ARRAY;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MaxScoreCache(ImpactsSource impactsSource, Lucene.Search.Similarities.Similarity.SimScorer scorer)
    {
        this.impactsSource = impactsSource;
        this.bulkScorer = scorer.AsBulkSimScorer();
        this.globalMaxScore = scorer.Score(float.MaxValue, 1L);
        maxScoreCache = new float[0];
        maxScoreCacheUpTo = new int[0];
    }

    /// <summary>
    /// Implement the contract of {@link Scorer#advanceShallow(int)} based on the wrapped {@link
    /// ImpactsSource}.
    /// </summary>
    /// <remarks>@seeScorer#advanceShallow(int)</remarks>
    public int AdvanceShallow(int target)
    {
        impactsSource.AdvanceShallow(target);
        Impacts impacts = impactsSource.GetImpacts();
        return impacts.GetDocIdUpTo(0);
    }

    private void EnsureCacheSize(int size)
    {
        if (maxScoreCache.Length < size)
        {
            int oldLength = maxScoreCache.Length;
            maxScoreCache = ArrayUtil.Grow(maxScoreCache, size);
            maxScoreCacheUpTo = ArrayUtil.GrowExact(maxScoreCacheUpTo, maxScoreCache.Length);
            DummyArrays.Fill(maxScoreCacheUpTo, oldLength, maxScoreCacheUpTo.Length, -1);
        }
    }

    private float ComputeMaxScore(FreqAndNormBuffer impacts)
    {
        int size = impacts.size;
        if (spare.Length < size)
        {
            spare = new float[ArrayUtil.Oversize(size, sizeof(float))];
        }

        for (int i = 0; i < size; ++i)
        {
            spare[i] = impacts.freqs[i];
        }

        bulkScorer.Score(size, spare, impacts.norms, spare);
        float maxScore = 0;
        for (int i = 0; i < size; ++i)
        {
            maxScore = Math.Max(maxScore, spare[i]);
        }

        return maxScore;
    }

    /// <summary>
    /// Return the maximum score up to upTo included.
    /// </summary>
    /// <remarks>@seeScorer#getMaxScore(int)</remarks>
    public float GetMaxScore(int upTo)
    {
        int level = GetLevel(upTo);
        if (level == -1)
        {
            return globalMaxScore;
        }

        return GetMaxScoreForLevel(level);
    }

    /// <summary>
    /// Return the first level that includes all doc IDs up to {@code upTo}, or -1 if there is no such
    /// level.
    /// </summary>
    private int GetLevel(int upTo)
    {
        Impacts impacts = impactsSource.GetImpacts();
        for (int level = 0, numLevels = impacts.NumLevels(); level < numLevels; ++level)
        {
            int impactsUpTo = impacts.GetDocIdUpTo(level);
            if (upTo <= impactsUpTo)
            {
                return level;
            }
        }

        return -1;
    }

    internal float GetMaxScoreForLevelZero()
    {
        return GetMaxScoreForLevel(0);
    }

    /// <summary>
    /// Return the maximum score for the given {@code level}.
    /// </summary>
    private float GetMaxScoreForLevel(int level)
    {
        if (Asserts.Enabled && !(level >= 0))
            throw new InvalidOperationException("level must not be a negative integer; got " + level);
        Impacts impacts = impactsSource.GetImpacts();
        EnsureCacheSize(level + 1);
        int levelUpTo = impacts.GetDocIdUpTo(level);
        if (maxScoreCacheUpTo[level] < levelUpTo)
        {
            maxScoreCache[level] = ComputeMaxScore(impacts.GetImpacts(level));
            maxScoreCacheUpTo[level] = levelUpTo;
        }

        return maxScoreCache[level];
    }

    /// <summary>
    /// Return the maximum level at which scores are all less than {@code minScore}, or -1 if none.
    /// </summary>
    private int GetSkipLevel(Impacts impacts, float minScore)
    {
        int numLevels = impacts.NumLevels();
        for (int level = 0; level < numLevels; ++level)
        {
            if (GetMaxScoreForLevel(level) >= minScore)
            {
                return level - 1;
            }
        }

        return numLevels - 1;
    }

    /// <summary>
    /// Return the an inclusive upper bound of documents that all have a score that is less than {@code
    /// minScore}, or {@code -1} if the current document may be competitive.
    /// </summary>
    internal int GetSkipUpTo(float minScore)
    {
        Impacts impacts = impactsSource.GetImpacts();
        int level = GetSkipLevel(impacts, minScore);
        if (level == -1)
        {
            return -1;
        }

        return impacts.GetDocIdUpTo(level);
    }
}