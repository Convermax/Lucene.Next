using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Util;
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
        private TimeExceededException() : base("TimeLimit Exceeded")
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
    /// Create a TimeLimitingBulkScorer wrapper over another {@link BulkScorer} with a specified
    /// timeout.
    /// </summary>
    /// <param name = "bulkScorer">the wrapped {@link BulkScorer}</param>
    /// <param name = "queryTimeout">max time allowed for collecting hits after which {@link
    ///     TimeLimitingBulkScorer.TimeExceededException} is thrown</param>
    public TimeLimitingBulkScorer(BulkScorer bulkScorer, QueryTimeout queryTimeout)
    {
        this.@in = Objects.RequireNonNull(bulkScorer);
        this.queryTimeout = Objects.RequireNonNull(queryTimeout);
    }

    public override int Score(LeafCollector collector, Bits acceptDocs, int min, int max)
    {
        int interval = INTERVAL;
        while (min < max)
        {
            int newMax = (int)(Math.Min((long)(min) + interval, max));
            int newInterval = interval + (interval >> 1); // increase the interval by 50% on each iteration
            // overflow check
            if (interval < newInterval)
            {
                interval = newInterval;
            }

            if (queryTimeout.ShouldExit())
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