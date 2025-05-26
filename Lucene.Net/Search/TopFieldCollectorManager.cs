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
public class TopFieldCollectorManager : CollectorManager<TopFieldCollector, TopFieldDocs>
{
    private readonly Sort sort;
    private readonly int numHits;
    private readonly FieldDoc after;
    private readonly HitsThresholdChecker hitsThresholdChecker;
    private readonly MaxScoreAccumulator minScoreAcc;
    private readonly IList<TopFieldCollector> collectors;
    private readonly bool supportsConcurrency;
    private bool collectorCreated;
    /// <summary>
    /// Creates a new {@link TopFieldCollectorManager} from the given arguments.
    /// 
    /// <p><b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <code>numHits</code>.
    /// </summary>
    /// <param name = "sort">the sort criteria (SortFields).</param>
    /// <param name = "numHits">the number of results to collect.</param>
    /// <param name = "after">the previous doc after which matching docs will be collected.</param>
    /// <param name = "totalHitsThreshold">the number of docs to count accurately. If the query matches more
    ///     than {@code totalHitsThreshold} hits then its hit count will be a lower bound. On the other
    ///     hand if the query matches less than or exactly {@code totalHitsThreshold} hits then the hit
    ///     count of the result will be accurate. {@link Integer#MAX_VALUE} may be used to make the hit
    ///     count accurate, but this will also make query processing slower.</param>
    /// <param name = "supportsConcurrency">to use thread-safe and slower internal states for count tracking.</param>
    public TopFieldCollectorManager(Sort sort, int numHits, FieldDoc after, int totalHitsThreshold, bool supportsConcurrency)
    {
        if (totalHitsThreshold < 0)
        {
            throw new ArgumentException("totalHitsThreshold must be >= 0, got " + totalHitsThreshold);
        }

        if (numHits <= 0)
        {
            throw new ArgumentException("numHits must be > 0; please use TotalHitCountCollector if you just need the total hit count");
        }

        if (sort.GetSort().Length == 0)
        {
            throw new ArgumentException("Sort must contain at least one field");
        }

        if (after != null)
        {
            if (after.fields == null)
            {
                throw new ArgumentException("after.fields wasn't set; you must pass fillFields=true for the previous search");
            }

            if (after.fields.Length != sort.GetSort().Length)
            {
                throw new ArgumentException("after.fields has " + after.fields.Length + " values but sort has " + sort.GetSort().Length);
            }
        }

        this.sort = sort;
        this.numHits = numHits;
        this.after = after;
        this.supportsConcurrency = supportsConcurrency;
        this.hitsThresholdChecker = supportsConcurrency ? HitsThresholdChecker.CreateShared(Math.Max(totalHitsThreshold, numHits)) : HitsThresholdChecker.Create(Math.Max(totalHitsThreshold, numHits));
        this.minScoreAcc = supportsConcurrency ? new MaxScoreAccumulator() : null;
        this.collectors = new List();
    }

    /// <summary>
    /// Creates a new {@link TopFieldCollectorManager} from the given arguments, with thread-safe
    /// internal states.
    /// 
    /// <p><b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <code>numHits</code>.
    /// </summary>
    /// <param name = "sort">the sort criteria (SortFields).</param>
    /// <param name = "numHits">the number of results to collect.</param>
    /// <param name = "after">the previous doc after which matching docs will be collected.</param>
    /// <param name = "totalHitsThreshold">the number of docs to count accurately. If the query matches more
    ///     than {@code totalHitsThreshold} hits then its hit count will be a lower bound. On the other
    ///     hand if the query matches less than or exactly {@code totalHitsThreshold} hits then the hit
    ///     count of the result will be accurate. {@link Integer#MAX_VALUE} may be used to make the hit
    ///     count accurate, but this will also make query processing slower.</param>
    public TopFieldCollectorManager(Sort sort, int numHits, FieldDoc after, int totalHitsThreshold) : this(sort, numHits, after, totalHitsThreshold, true)
    {
    }

    /// <summary>
    /// Creates a new {@link TopFieldCollectorManager} from the given arguments, with thread-safe
    /// internal states.
    /// 
    /// <p><b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <code>numHits</code>.
    /// </summary>
    /// <param name = "sort">the sort criteria (SortFields).</param>
    /// <param name = "numHits">the number of results to collect.</param>
    /// <param name = "totalHitsThreshold">the number of docs to count accurately. If the query matches more
    ///     than {@code totalHitsThreshold} hits then its hit count will be a lower bound. On the other
    ///     hand if the query matches less than or exactly {@code totalHitsThreshold} hits then the hit
    ///     count of the result will be accurate. {@link Integer#MAX_VALUE} may be used to make the hit
    ///     count accurate, but this will also make query processing slower.</param>
    public TopFieldCollectorManager(Sort sort, int numHits, int totalHitsThreshold) : this(sort, numHits, null, totalHitsThreshold, true)
    {
    }

    public virtual TopFieldCollector NewCollector()
    {
        if (collectorCreated && supportsConcurrency == false)
        {
            throw new InvalidOperationException("This TopFieldCollectorManager was created without concurrency (supportsConcurrency=false), but multiple collectors are being created");
        }
        else
        {
            collectorCreated = true;
        }

        FieldValueHitQueue<FieldValueHitQueue.Entry> queue = FieldValueHitQueue.Create(sort.GetSort(), numHits);
        TopFieldCollector collector;
        if (after == null)
        {
            // inform a comparator that sort is based on this single field
            // to enable some optimizations for skipping over non-competitive documents
            // We can't set single sort when the `after` parameter is non-null as it's
            // an implicit sort over the document id.
            if (queue.comparators.length == 1)
            {
                queue.comparators[0].SetSingleSort();
            }

            collector = new TopFieldCollector.SimpleFieldCollector(sort, queue, numHits, hitsThresholdChecker, minScoreAcc);
        }
        else
        {
            if (after.fields == null)
            {
                throw new ArgumentException("after.fields wasn't set; you must pass fillFields=true for the previous search");
            }

            if (after.fields.Length != sort.GetSort().Length)
            {
                throw new ArgumentException("after.fields has " + after.fields.Length + " values but sort has " + sort.GetSort().Length);
            }

            collector = new TopFieldCollector.PagingFieldCollector(sort, queue, after, numHits, hitsThresholdChecker, minScoreAcc);
        }

        collectors.Add(collector);
        return collector;
    }

    public virtual TopFieldDocs Reduce(Collection<TopFieldCollector> collectors)
    {
        TopFieldDocs[] topDocs = new TopFieldDocs[collectors.Count];
        int i = 0;
        foreach (TopFieldCollector collector in collectors)
        {
            topDocs[i++] = collector.TopDocs();
        }

        return TopDocs.Merge(sort, 0, numHits, topDocs);
    }

    public virtual IList<TopFieldCollector> GetCollectors()
    {
        return collectors;
    }
}