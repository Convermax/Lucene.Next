using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Knn;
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
public class TimeLimitingKnnCollectorManager : KnnCollectorManager
{
    private readonly KnnCollectorManager @delegate;
    private readonly QueryTimeout queryTimeout;
    public TimeLimitingKnnCollectorManager(KnnCollectorManager @delegate, QueryTimeout timeout)
    {
        this.@delegate = @delegate;
        this.queryTimeout = timeout;
    }

    /// <summary>
    /// Get the configured {@link QueryTimeout} for terminating graph and exact searches.
    /// </summary>
    public virtual QueryTimeout GetQueryTimeout()
    {
        return queryTimeout;
    }

    public virtual KnnCollector NewCollector(int visitedLimit, LeafReaderContext context)
    {
        KnnCollector collector = @delegate.NewCollector(visitedLimit, context);
        if (queryTimeout == null)
        {
            return collector;
        }

        return new TimeLimitingKnnCollector(collector);
    }

    internal class TimeLimitingKnnCollector : KnnCollector
    {
        private readonly KnnCollector collector;
        internal TimeLimitingKnnCollector(KnnCollector collector)
        {
            this.collector = collector;
        }

        public virtual bool EarlyTerminated()
        {
            return this.pclass.queryTimeout.ShouldExit() || collector.EarlyTerminated();
        }

        public virtual void IncVisitedCount(int count)
        {
            collector.IncVisitedCount(count);
        }

        public virtual long VisitedCount()
        {
            return collector.VisitedCount();
        }

        public virtual long VisitLimit()
        {
            return collector.VisitLimit();
        }

        public virtual int K()
        {
            return collector.K();
        }

        public virtual bool Collect(int docId, float similarity)
        {
            return collector.Collect(docId, similarity);
        }

        public virtual float MinCompetitiveSimilarity()
        {
            return collector.MinCompetitiveSimilarity();
        }

        public virtual TopDocs TopDocs()
        {
            TopDocs docs = collector.TopDocs();
            // Mark results as partial if timeout is met
            TotalHits.Relation relation = this.pclass.queryTimeout.ShouldExit() ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : docs.totalHits.Relation();
            return new TopDocs(new TotalHits(docs.totalHits.Value(), relation), docs.scoreDocs);
        }

        private readonly TimeLimitingKnnCollectorManager pclass;
    }
}