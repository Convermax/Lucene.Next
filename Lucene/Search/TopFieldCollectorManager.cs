namespace Lucene.Search;

/// <summary>
/// <para>
/// Create a TopFieldCollectorManager which uses a shared hit counter to maintain number of hits and
/// a shared <see cref="MaxScoreAccumulator"/> to propagate the minimum score across segments if the
/// primary sort is by relevancy.
/// </para>
/// <para>
/// Note that a new collectorManager should be created for each search due to its internal states.
/// </para>
/// </summary>
public class TopFieldCollectorManager : ICollectorManager<TopFieldCollector, TopFieldDocs>
{
    private readonly Sort sort;
    private readonly int numHits;
    private readonly FieldDoc after;
    private readonly int totalHitsThreshold;
    private readonly MaxScoreAccumulator minScoreAcc;

    /// <summary>
    /// <para>
    /// Creates a new <see cref="Lucene.Search.TopFieldCollectorManager"/> from the given arguments.
    /// </para>
    /// <para>
    /// Thread safety is guaranteed for the shared internal states (hit counting, minimum score
    /// propagation) across collectors created by <see cref="NewCollector()"/>. Note that <see cref="NewCollector()"/> itself is designed to be called from a single thread; <see cref="IndexSearcher"/>
    /// handles this by calling it sequentially before parallel slice execution.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <c>numHits</c>.
    /// </para>
    /// </summary>
    /// <param name="sort">the sort criteria (SortFields).</param>
    /// <param name="numHits">the number of results to collect.</param>
    /// <param name="after">the previous doc after which matching docs will be collected.</param>
    /// <param name="totalHitsThreshold">the number of docs to count accurately. If the query matches more
    ///     than <c>totalHitsThreshold</c> hits then its hit count will be a lower bound. On the other
    ///     hand if the query matches less than or exactly <c>totalHitsThreshold</c> hits then the hit
    ///     count of the result will be accurate. <c>int.MaxValue</c> may be used to make the hit
    ///     count accurate, but this will also make query processing slower.</param>
    public TopFieldCollectorManager(Sort sort, int numHits, FieldDoc after, int totalHitsThreshold)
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
            if (after.Fields == null)
            {
                throw new ArgumentException("after.fields wasn't set; you must pass fillFields=true for the previous search");
            }

            if (after.Fields.Length != sort.GetSort().Length)
            {
                throw new ArgumentException("after.fields has " + after.Fields.Length + " values but sort has " + sort.GetSort().Length);
            }
        }

        this.sort = sort;
        this.numHits = numHits;
        this.after = after;
        this.totalHitsThreshold = totalHitsThreshold;
        this.minScoreAcc = totalHitsThreshold != int.MaxValue ? new MaxScoreAccumulator() : null;
    }

    /// <summary>
    /// <para>
    /// Creates a new <see cref="Lucene.Search.TopFieldCollectorManager"/> from the given arguments.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The instances returned by this method pre-allocate a full array of length
    /// <c>numHits</c>.
    /// </para>
    /// </summary>
    /// <param name="sort">the sort criteria (SortFields).</param>
    /// <param name="numHits">the number of results to collect.</param>
    /// <param name="totalHitsThreshold">the number of docs to count accurately. If the query matches more
    ///     than <c>totalHitsThreshold</c> hits then its hit count will be a lower bound. On the other
    ///     hand if the query matches less than or exactly <c>totalHitsThreshold</c> hits then the hit
    ///     count of the result will be accurate. <c>int.MaxValue</c> may be used to make the hit
    ///     count accurate, but this will also make query processing slower.</param>
    public TopFieldCollectorManager(Sort sort, int numHits, int totalHitsThreshold) : this(sort, numHits, null, totalHitsThreshold)
    {
    }

    public virtual TopFieldCollector NewCollector()
    {
        FieldValueHitQueue<FieldValueHitQueue.Entry> queue = FieldValueHitQueue<FieldValueHitQueue.Entry>.Create<FieldValueHitQueue.Entry>(sort.GetSort(), numHits);
        TopFieldCollector collector;
        if (after == null)
        {
            collector = new TopFieldCollector.SimpleFieldCollector(sort, queue, numHits, totalHitsThreshold, minScoreAcc);
        }
        else
        {
            if (after.Fields == null)
            {
                throw new ArgumentException("after.fields wasn't set; you must pass fillFields=true for the previous search");
            }

            if (after.Fields.Length != sort.GetSort().Length)
            {
                throw new ArgumentException("after.fields has " + after.Fields.Length + " values but sort has " + sort.GetSort().Length);
            }

            collector = new TopFieldCollector.PagingFieldCollector(sort, queue, after, numHits, totalHitsThreshold, minScoreAcc);
        }

        return collector;
    }

    public virtual TopFieldDocs Reduce(ICollection<TopFieldCollector> collectors)
    {
        if (collectors.Count == 1)
        {
            // nothing to merge
            return collectors.First().GetTopDocs();
        }

        TopFieldDocs[] topDocs = new TopFieldDocs[collectors.Count];
        int i = 0;
        foreach (TopFieldCollector collector in collectors)
        {
            topDocs[i++] = collector.GetTopDocs();
        }

        return TopDocs.Merge(sort, 0, numHits, topDocs);
    }
}
