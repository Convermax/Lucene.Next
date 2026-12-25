using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// The <see cref="TimeLimitingBulkScorer"/> is used to timeout search requests that take longer than the
/// maximum allowed search time limit. After this time is exceeded, the search thread is stopped by
/// throwing a <see cref="Lucene.Search.TimeLimitingBulkScorer.TimeExceededException"/>.
/// </summary>
/// <remarks>See <c>Lucene.Index.ExitableDirectoryReader</c></remarks>
internal sealed class TimeLimitingBulkScorer : BulkScorer
{
    // We score chunks of documents at a time so as to avoid the cost of checking the timeout for
    // every document we score.
    internal static readonly int INTERVAL = 100;
    /// <summary>
    /// Thrown when elapsed search time exceeds allowed search time.
    /// </summary>
    internal class TimeExceededException : Exception
    {
        internal TimeExceededException() : base("TimeLimit Exceeded")
        {
        }

        public virtual Exception FillInStackTrace()
        {
            // never re-thrown so we can save the expensive stacktrace
            return this;
        }
    }

    private readonly BulkScorer @in;
    private readonly QueryTimeout queryTimeout;
    /// <summary>
    /// Create a TimeLimitingBulkScorer wrapper over another <see cref="BulkScorer"/> with a specified
    /// timeout.
    /// </summary>
    /// <param name="bulkScorer">the wrapped <see cref="BulkScorer"/></param>
    /// <param name="queryTimeout">max time allowed for collecting hits after which <see cref="Lucene.Search.TimeLimitingBulkScorer.TimeExceededException"/> is thrown</param>
    public TimeLimitingBulkScorer(BulkScorer bulkScorer, QueryTimeout queryTimeout)
    {
        this.@in = Objects.RequireNonNull(bulkScorer);
        this.queryTimeout = Objects.RequireNonNull(queryTimeout);
    }

    public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
    {
        int interval = INTERVAL;
        while (min < max)
        {
            int newMax = MathUtil.UnsignedMin(min + interval, max);
            int newInterval = interval + (interval >> 1); // increase the interval by 50% on each iteration
            // overflow check
            if (interval < newInterval)
            {
                interval = newInterval;
            }

            if (queryTimeout())
            {
                throw new TimeLimitingBulkScorer.TimeExceededException();
            }

            // in is the wrapped bulk scorer
            min = @in.Score(collector, acceptDocs, min, newMax);
        }

        return min;
    }

    public override long Cost()
    {
        return @in.Cost();
    }
}
