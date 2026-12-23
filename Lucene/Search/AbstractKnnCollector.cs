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
public abstract class AbstractKnnCollector : KnnCollector
{
    protected long visitedCount;
    private readonly long visitLimit;
    private readonly KnnSearchStrategy searchStrategy;
    private readonly int k;
    protected AbstractKnnCollector(int k, long visitLimit, KnnSearchStrategy searchStrategy)
    {
        this.k = k;
        this.searchStrategy = searchStrategy;
        this.visitLimit = visitLimit;
    }

    protected AbstractKnnCollector(int k, long visitLimit) : this(k, visitLimit, null)
    {
    }

    public bool EarlyTerminated()
    {
        return visitedCount >= visitLimit;
    }

    public void IncVisitedCount(int count)
    {
        if (Asserts.Enabled && !(count >= 0))
            throw new InvalidOperationException("count>=0");
        this.visitedCount += count;
    }

    public long VisitedCount()
    {
        return visitedCount;
    }

    public long VisitLimit()
    {
        return visitLimit;
    }

    public int K()
    {
        return k;
    }

    public abstract bool Collect(int docId, float similarity);
    public abstract int NumCollected();
    public abstract float MinCompetitiveSimilarity();
    public abstract TopDocs TopDocs();
    public virtual KnnSearchStrategy GetSearchStrategy()
    {
        return searchStrategy;
    }
}