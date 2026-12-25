using Lucene.Search.Similarities;
using Lucene.Index;
using Lucene.Internal.Hppc;
using Lucene.Util;
using static Lucene.Search.Similarities.Similarity;

namespace Lucene.Search;

/// <summary>
/// Compute maximum scores based on <see cref="Impacts"/> and keep them in a cache in order not to run
/// expensive similarity score computations multiple times on the same data.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class MaxScoreCache
{
    private readonly IImpactsSource impactsSource;
    private readonly IBulkSimScorer bulkScorer;
    private readonly float globalMaxScore;
    private float[] maxScoreCache;
    private int[] maxScoreCacheUpTo;
    private float[] spare = FloatArrayList.EMPTY_ARRAY;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public MaxScoreCache(IImpactsSource impactsSource, Similarity.SimScorer scorer)
    {
        this.impactsSource = impactsSource;
        this.bulkScorer = scorer.AsBulkSimScorer();
        this.globalMaxScore = scorer.Score(float.MaxValue, 1L);
        maxScoreCache = new float[0];
        maxScoreCacheUpTo = new int[0];
    }

    /// <summary>
    /// Implement the contract of <see cref="Scorer.AdvanceShallow(int)"/> based on the wrapped <see cref="IImpactsSource"/>.
    /// </summary>
    /// <seealso cref="Scorer.AdvanceShallow(int)"/>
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
            Arrays.Fill(maxScoreCacheUpTo, oldLength, maxScoreCacheUpTo.Length, -1);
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
    /// <seealso cref="Scorer.GetMaxScore(int)"/>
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
    /// Return the first level that includes all doc IDs up to <c>upTo</c>, or -1 if there is no such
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
    /// Return the maximum score for the given <c>level</c>.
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
    /// Return the maximum level at which scores are all less than <c>minScore</c>, or -1 if none.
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
    /// Return the an inclusive upper bound of documents that all have a score that is less than <c>minScore</c>, or <c>-1</c> if the current document may be competitive.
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
