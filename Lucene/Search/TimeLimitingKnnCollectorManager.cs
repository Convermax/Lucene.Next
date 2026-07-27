using Lucene.Index;
using Lucene.Search.Knn;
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

    public virtual KnnCollector NewCollector(int visitedLimit, KnnSearchStrategy searchStrategy, LeafReaderContext context)
    {
        KnnCollector collector = @delegate.NewCollector(visitedLimit, searchStrategy, context);
        if (queryTimeout == null)
        {
            return collector;
        }

        return new TimeLimitingKnnCollector(this, collector);
    }

    internal class TimeLimitingKnnCollector : KnnCollector.Decorator
    {
        public TimeLimitingKnnCollector(TimeLimitingKnnCollectorManager pclass, KnnCollector collector) : base(collector)
        {
            this.pclass = pclass;
        }

        public override bool EarlyTerminated()
        {
            return this.pclass.queryTimeout() || base.EarlyTerminated();
        }

        public override TopDocs TopDocs()
        {
            TopDocs docs = base.TopDocs();
            // Mark results as partial if timeout is met
            TotalHits.Relation relation = this.pclass.queryTimeout() ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : docs.totalHits.relation;
            return new TopDocs(new TotalHits(docs.totalHits.value, relation), docs.scoreDocs);
        }

        private readonly TimeLimitingKnnCollectorManager pclass;
    }
}