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
public class UsageTrackingQueryCachingPolicy : QueryCachingPolicy
{
    // the hash code that we use as a sentinel in the ring buffer.
    private static readonly int SENTINEL = int.MinValue;
    private static bool IsPointQuery(Query query)
    {
        // we need to check for super classes because we occasionally use anonymous
        // sub classes of eg. PointRangeQuery
        for (Type clazz = query.GetType(); clazz != typeof(Query); clazz = clazz.GetSuperclass())
        {
            string simpleName = clazz.GetSimpleName();
            if (simpleName.StartsWith("Point", StringComparison.Ordinal) && simpleName.EndsWith("Query", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsCostly(Query query)
    {
        // This does not measure the cost of iterating over the filter (for this we
        // already have the DocIdSetIterator#cost API) but the cost to build the
        // DocIdSet in the first place
        return query is MultiTermQuery || query is MultiTermQueryConstantScoreBlendedWrapper<MultiTermQuery> || query is MultiTermQueryConstantScoreWrapper<MultiTermQuery> || query is TermInSetQuery || IsPointQuery(query);
    }

    private static bool ShouldNeverCache(Query query)
    {
        if (query is TermQuery)
        {
            // We do not bother caching term queries since they are already plenty fast.
            return true;
        }

        if (query is FieldExistsQuery)
        {
            // We do not bother caching FieldExistsQuery queries since they are already plenty fast.
            return true;
        }

        if (query is MatchAllDocsQuery)
        {
            // MatchAllDocsQuery has an iterator that is faster than what a bit set could do.
            return true;
        }

        // For the below queries, it's cheap to notice they cannot match any docs so
        // we do not bother caching them.
        if (query is MatchNoDocsQuery)
        {
            return true;
        }

        if (query is BooleanQuery bq)
        {
            if (bq.Clauses().IsEmpty())
            {
                return true;
            }
        }

        if (query is DisjunctionMaxQuery dmq)
        {
            if (dmq.GetDisjuncts().IsEmpty())
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Recently used hash codes. The history is striped so that concurrent searches on different
    /// queries do not contend on a single lock, see {@link StripedFrequencyTracker}.
    /// </summary>
    private readonly StripedFrequencyTracker recentlyUsedFilters;
    /// <summary>
    /// Expert: Create a new instance with a configurable history size. Beware of passing too large
    /// values for the size of the history, either {@link #minFrequencyToCache} returns low values and
    /// this means some filters that are rarely used will be cached, which would hurt performance. Or
    /// {@link #minFrequencyToCache} returns high values that are function of the size of the history
    /// but then filters will be slow to make it to the cache.
    ///
    /// <p>Internally the history is split into stripes of 32 to 64 entries (a single stripe is used
    /// for histories smaller than 64), and a query only competes for history slots with the queries of
    /// its own stripe. The default history of 256 is split into 8 stripes.
    /// </summary>
    /// <param name = "historySize">the number of recently used filters to track</param>
    public UsageTrackingQueryCachingPolicy(int historySize)
    {
        this.recentlyUsedFilters = new StripedFrequencyTracker(historySize, SENTINEL);
    }

    /// <summary>
    /// Create a new instance with an history size of 256. This should be a good default for most
    /// cases.
    /// </summary>
    public UsageTrackingQueryCachingPolicy() : this(256)
    {
    }

    /// <summary>
    /// For a given filter, return how many times it should appear in the history before being cached.
    /// The default implementation returns 2 for filters that need to evaluate against the entire index
    /// to build a {@link DocIdSetIterator}, like {@link MultiTermQuery}, point-based queries or {@link
    /// TermInSetQuery}, and 5 for other filters.
    /// </summary>
    protected internal virtual int MinFrequencyToCache(Query query)
    {
        if (IsCostly(query))
        {
            return 2;
        }
        else
        {
            // default: cache after the filter has been seen 5 times
            int minFrequency = 5;
            if (query is BooleanQuery || query is DisjunctionMaxQuery)
            {
                // Say you keep reusing a boolean query that looks like "A OR B" and
                // never use the A and B queries out of that context. 5 times after it
                // has been used, we would cache both A, B and A OR B, which is
                // wasteful. So instead we cache compound queries a bit earlier so that
                // we would only cache "A OR B" in that case.
                minFrequency--;
            }

            return minFrequency;
        }
    }

    public virtual void OnUse(Query query)
    {
        if (Asserts.Enabled && !(query is BoostQuery == false))
            throw new InvalidOperationException("queryisBoostQuery==false");
        if (Asserts.Enabled && !(query is ConstantScoreQuery == false))
            throw new InvalidOperationException("queryisConstantScoreQuery==false");
        if (ShouldNeverCache(query))
        {
            return;
        }

        // we only track hash codes to avoid holding references to possible
        // large queries; this may cause rare false positives, but at worse
        // this just means we cache a query that was not in fact used enough:
        int hashCode = query.GetHashCode();
        recentlyUsedFilters.Add(hashCode);
    }

    internal virtual int Frequency(Query query)
    {
        if (Asserts.Enabled && !(query is BoostQuery == false))
            throw new InvalidOperationException("queryisBoostQuery==false");
        if (Asserts.Enabled && !(query is ConstantScoreQuery == false))
            throw new InvalidOperationException("queryisConstantScoreQuery==false");
        int hashCode = query.GetHashCode();
        return recentlyUsedFilters.Frequency(hashCode);
    }

    public virtual bool ShouldCache(Query query)
    {
        if (ShouldNeverCache(query))
        {
            return false;
        }

        int frequency = Frequency(query);
        int minFrequency = MinFrequencyToCache(query);
        return frequency >= minFrequency;
    }
}