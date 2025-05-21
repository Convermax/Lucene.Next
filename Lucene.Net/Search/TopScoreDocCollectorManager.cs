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
public class TopScoreDocCollectorManager : CollectorManager<TopScoreDocCollector, TopDocs>
{
    private readonly int numHits;
    private readonly ScoreDoc after;
    private readonly HitsThresholdChecker hitsThresholdChecker;
    private readonly MaxScoreAccumulator minScoreAcc;
    private readonly bool supportsConcurrency;
    private bool collectorCreated;
    /// <summary>
    /// Creates a new {@link TopScoreDocCollectorManager} given the number of hits to collect and the
    /// number of hits to count accurately.
    /// 
    /// <p><b>NOTE</b>: If the total hit count of the top docs is less than or exactly {@code
    /// totalHitsThreshold} then this value is accurate. On the other hand, if the {@link
    /// TopDocs#totalHits} value is greater than {@code totalHitsThreshold} then its value is a lower
    /// bound of the hit count. A value of {@link Integer#MAX_VALUE} will make the hit count accurate
    /// but will also likely make query processing slower.
    /// 
    /// <p><b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <code>numHits</code>, and fill the array with sentinel objects.
    /// </summary>
    /// <param name = "numHits">the number of results to collect.</param>
    /// <param name = "after">the previous doc after which matching docs will be collected.</param>
    /// <param name = "totalHitsThreshold">the number of docs to count accurately. If the query matches more
    ///     than {@code totalHitsThreshold} hits then its hit count will be a lower bound. On the other
    ///     hand if the query matches less than or exactly {@code totalHitsThreshold} hits then the hit
    ///     count of the result will be accurate. {@link Integer#MAX_VALUE} may be used to make the hit
    ///     count accurate, but this will also make query processing slower.</param>
    /// <param name = "supportsConcurrency">to use thread-safe and slower internal states for count tracking.</param>
    public TopScoreDocCollectorManager(int numHits, ScoreDoc after, int totalHitsThreshold, bool supportsConcurrency)
    {
        if (totalHitsThreshold < 0)
        {
            throw new ArgumentException("totalHitsThreshold must be >= 0, got " + totalHitsThreshold);
        }

        if (numHits <= 0)
        {
            throw new ArgumentException("numHits must be > 0; please use TotalHitCountCollectorManager if you just need the total hit count");
        }

        this.numHits = numHits;
        this.after = after;
        this.supportsConcurrency = supportsConcurrency;
        this.hitsThresholdChecker = supportsConcurrency ? HitsThresholdChecker.CreateShared(Math.Max(totalHitsThreshold, numHits)) : HitsThresholdChecker.Create(Math.Max(totalHitsThreshold, numHits));
        this.minScoreAcc = supportsConcurrency ? new MaxScoreAccumulator() : null;
    }

    /// <summary>
    /// Creates a new {@link TopScoreDocCollectorManager} given the number of hits to collect and the
    /// number of hits to count accurately, with thread-safe internal states.
    /// 
    /// <p><b>NOTE</b>: If the total hit count of the top docs is less than or exactly {@code
    /// totalHitsThreshold} then this value is accurate. On the other hand, if the {@link
    /// TopDocs#totalHits} value is greater than {@code totalHitsThreshold} then its value is a lower
    /// bound of the hit count. A value of {@link Integer#MAX_VALUE} will make the hit count accurate
    /// but will also likely make query processing slower.
    /// 
    /// <p><b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <code>numHits</code>, and fill the array with sentinel objects.
    /// </summary>
    /// <param name = "numHits">the number of results to collect.</param>
    /// <param name = "after">the previous doc after which matching docs will be collected.</param>
    /// <param name = "totalHitsThreshold">the number of docs to count accurately. If the query matches more
    ///     than {@code totalHitsThreshold} hits then its hit count will be a lower bound. On the other
    ///     hand if the query matches less than or exactly {@code totalHitsThreshold} hits then the hit
    ///     count of the result will be accurate. {@link Integer#MAX_VALUE} may be used to make the hit
    ///     count accurate, but this will also make query processing slower.</param>
    public TopScoreDocCollectorManager(int numHits, ScoreDoc after, int totalHitsThreshold) : this(numHits, after, totalHitsThreshold, true)
    {
    }

    /// <summary>
    /// Creates a new {@link TopScoreDocCollectorManager} given the number of hits to collect and the
    /// number of hits to count accurately, with thread-safe internal states.
    /// 
    /// <p><b>NOTE</b>: If the total hit count of the top docs is less than or exactly {@code
    /// totalHitsThreshold} then this value is accurate. On the other hand, if the {@link
    /// TopDocs#totalHits} value is greater than {@code totalHitsThreshold} then its value is a lower
    /// bound of the hit count. A value of {@link Integer#MAX_VALUE} will make the hit count accurate
    /// but will also likely make query processing slower.
    /// 
    /// <p><b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <code>numHits</code>, and fill the array with sentinel objects.
    /// </summary>
    /// <param name = "numHits">the number of results to collect.</param>
    /// <param name = "totalHitsThreshold">the number of docs to count accurately. If the query matches more
    ///     than {@code totalHitsThreshold} hits then its hit count will be a lower bound. On the other
    ///     hand if the query matches less than or exactly {@code totalHitsThreshold} hits then the hit
    ///     count of the result will be accurate. {@link Integer#MAX_VALUE} may be used to make the hit
    ///     count accurate, but this will also make query processing slower.</param>
    public TopScoreDocCollectorManager(int numHits, int totalHitsThreshold) : this(numHits, null, totalHitsThreshold, true)
    {
    }

    public virtual TopScoreDocCollector NewCollector()
    {
        if (collectorCreated && supportsConcurrency == false)
        {
            throw new InvalidOperationException("This TopScoreDocCollectorManager was created without concurrency (supportsConcurrency=false), but multiple collectors are being created");
        }
        else
        {
            collectorCreated = true;
        }

        if (after == null)
        {
            return new TopScoreDocCollector.SimpleTopScoreDocCollector(numHits, hitsThresholdChecker, minScoreAcc);
        }
        else
        {
            return new TopScoreDocCollector.PagingTopScoreDocCollector(numHits, after, hitsThresholdChecker, minScoreAcc);
        }
    }

    public virtual TopDocs Reduce(Collection<TopScoreDocCollector> collectors)
    {
        TopDocs[] topDocs = new TopDocs[collectors.Count];
        int i = 0;
        foreach (TopScoreDocCollector collector in collectors)
        {
            topDocs[i++] = collector.TopDocs();
        }

        return TopDocs.Merge(0, numHits, topDocs);
    }
}