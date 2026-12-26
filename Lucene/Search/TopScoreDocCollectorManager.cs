namespace Lucene.Search;

/// <summary>
/// <para>
/// Create a TopScoreDocCollectorManager which uses a shared hit counter to maintain number of hits
/// and a shared <see cref="MaxScoreAccumulator"/> to propagate the minimum score across segments
/// </para>
/// <para>
/// Note that a new collectorManager should be created for each search due to its internal states.
/// </para>
/// </summary>
public class TopScoreDocCollectorManager : ICollectorManager<TopScoreDocCollector, TopDocs>
{
    private readonly int numHits;
    private readonly ScoreDoc after;
    private readonly int totalHitsThreshold;
    private readonly MaxScoreAccumulator minScoreAcc;

    /// <summary>
    /// <para>
    /// Creates a new <see cref="Lucene.Search.TopScoreDocCollectorManager"/> given the number of hits to collect and the
    /// number of hits to count accurately, with thread-safe internal states.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: If the total hit count of the top docs is less than or exactly <c>totalHitsThreshold</c> then this value is accurate. On the other hand, if the <c>TopDocs.TotalHits</c> value is greater than <c>totalHitsThreshold</c> then its value is a lower
    /// bound of the hit count. A value of <c>int.MaxValue</c> will make the hit count accurate
    /// but will also likely make query processing slower.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <c>numHits</c>, and fill the array with sentinel objects.
    /// </para>
    /// </summary>
    /// <param name="numHits">the number of results to collect.</param>
    /// <param name="after">the previous doc after which matching docs will be collected.</param>
    /// <param name="totalHitsThreshold">the number of docs to count accurately. If the query matches more
    ///     than <c>totalHitsThreshold</c> hits then its hit count will be a lower bound. On the other
    ///     hand if the query matches less than or exactly <c>totalHitsThreshold</c> hits then the hit
    ///     count of the result will be accurate. <c>int.MaxValue</c> may be used to make the hit
    ///     count accurate, but this will also make query processing slower.</param>
    public TopScoreDocCollectorManager(int numHits, ScoreDoc after, int totalHitsThreshold)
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
        this.totalHitsThreshold = Math.Max(totalHitsThreshold, numHits);
        this.minScoreAcc = totalHitsThreshold != int.MaxValue ? new MaxScoreAccumulator() : null;
    }

    /// <summary>
    /// <para>
    /// Creates a new <see cref="Lucene.Search.TopScoreDocCollectorManager"/> given the number of hits to collect and the
    /// number of hits to count accurately, with thread-safe internal states.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: If the total hit count of the top docs is less than or exactly <c>totalHitsThreshold</c> then this value is accurate. On the other hand, if the <c>TopDocs.TotalHits</c> value is greater than <c>totalHitsThreshold</c> then its value is a lower
    /// bound of the hit count. A value of <c>int.MaxValue</c> will make the hit count accurate
    /// but will also likely make query processing slower.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <c>numHits</c>, and fill the array with sentinel objects.
    /// </para>
    /// </summary>
    /// <param name="numHits">the number of results to collect.</param>
    /// <param name="totalHitsThreshold">the number of docs to count accurately. If the query matches more
    ///     than <c>totalHitsThreshold</c> hits then its hit count will be a lower bound. On the other
    ///     hand if the query matches less than or exactly <c>totalHitsThreshold</c> hits then the hit
    ///     count of the result will be accurate. <c>int.MaxValue</c> may be used to make the hit
    ///     count accurate, but this will also make query processing slower.</param>
    public TopScoreDocCollectorManager(int numHits, int totalHitsThreshold) : this(numHits, null, totalHitsThreshold)
    {
    }

    public virtual TopScoreDocCollector NewCollector()
    {
        return new TopScoreDocCollector(numHits, after, totalHitsThreshold, minScoreAcc);
    }

    public virtual TopDocs Reduce(ICollection<TopScoreDocCollector> collectors)
    {
        if (collectors.Count == 1)
        {
            // nothing to merge
            return collectors.First().GetTopDocs();
        }

        TopDocs[] topDocs = new TopDocs[collectors.Count];
        int i = 0;
        foreach (TopScoreDocCollector collector in collectors)
        {
            topDocs[i++] = collector.GetTopDocs();
        }

        return TopDocs.Merge(0, numHits, topDocs);
    }
}
