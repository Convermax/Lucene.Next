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
internal abstract class HitsThresholdChecker
{
    /// <summary>
    /// Implementation of HitsThresholdChecker which allows global hit counting
    /// </summary>
    private class GlobalHitsThresholdChecker : HitsThresholdChecker
    {
        private readonly LongAdder globalHitCount = new LongAdder();
        // Cache whether the threshold has been reached already. It is not volatile or synchronized on
        // purpose to contain the overhead of reading the value similarly to what String#hashCode()
        // does. This does not affect correctness.
        private bool thresholdReached = false;
        internal GlobalHitsThresholdChecker(int totalHitsThreshold) : base(totalHitsThreshold)
        {
            if (!(totalHitsThreshold != int.MaxValue))
                Debug.Fail("totalHitsThreshold!=int.MaxValue");
        }

        internal override void IncrementHitCount()
        {
            if (thresholdReached == false)
            {
                globalHitCount.Increment();
            }
        }

        internal override bool IsThresholdReached()
        {
            if (thresholdReached)
            {
                return true;
            }

            if (globalHitCount.LongValue() > GetHitsThreshold())
            {
                thresholdReached = true;
                return true;
            }

            return false;
        }

        internal override ScoreMode ScoreMode()
        {
            return ScoreMode.TOP_SCORES;
        }
    }

    /// <summary>
    /// Default implementation of HitsThresholdChecker to be used for single threaded execution
    /// </summary>
    private class LocalHitsThresholdChecker : HitsThresholdChecker
    {
        private int hitCount;
        internal LocalHitsThresholdChecker(int totalHitsThreshold) : base(totalHitsThreshold)
        {
            if (!(totalHitsThreshold != int.MaxValue))
                Debug.Fail("totalHitsThreshold!=int.MaxValue");
        }

        internal override void IncrementHitCount()
        {
            ++hitCount;
        }

        internal override bool IsThresholdReached()
        {
            return hitCount > GetHitsThreshold();
        }

        internal override ScoreMode ScoreMode()
        {
            return ScoreMode.TOP_SCORES;
        }
    }

    /// <summary>
    /// No-op implementation of {@link HitsThresholdChecker} that does no counting, as the threshold
    /// can never be reached. This is useful for cases where early termination is never desired, so
    /// that the overhead of counting hits can be avoided.
    /// </summary>
    private static readonly HitsThresholdChecker EXACT_HITS_COUNT_THRESHOLD_CHECKER = new AnonymousHitsThresholdChecker(int.MaxValue);
    private sealed class AnonymousHitsThresholdChecker : HitsThresholdChecker
    {
        internal override void IncrementHitCount()
        {
        }

        internal override bool IsThresholdReached()
        {
            return false;
        }

        internal override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE;
        }
    }

    /*
     * Returns a threshold checker that is useful for single threaded searches
     */
    internal static HitsThresholdChecker Create(int totalHitsThreshold)
    {
        return totalHitsThreshold == int.MaxValue ? HitsThresholdChecker.EXACT_HITS_COUNT_THRESHOLD_CHECKER : new LocalHitsThresholdChecker(totalHitsThreshold);
    }

    /*
     * Returns a threshold checker that is based on a shared counter
     */
    internal static HitsThresholdChecker CreateShared(int totalHitsThreshold)
    {
        return totalHitsThreshold == int.MaxValue ? HitsThresholdChecker.EXACT_HITS_COUNT_THRESHOLD_CHECKER : new GlobalHitsThresholdChecker(totalHitsThreshold);
    }

    private readonly int totalHitsThreshold;
    internal HitsThresholdChecker(int totalHitsThreshold)
    {
        if (totalHitsThreshold < 0)
        {
            throw new ArgumentException("totalHitsThreshold must be >= 0, got " + totalHitsThreshold);
        }

        this.totalHitsThreshold = totalHitsThreshold;
    }

    internal int GetHitsThreshold()
    {
        return totalHitsThreshold;
    }

    internal abstract bool IsThresholdReached();
    internal abstract ScoreMode ScoreMode();
    internal abstract void IncrementHitCount();
}