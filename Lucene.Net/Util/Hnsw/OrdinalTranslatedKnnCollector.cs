using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Util.Hnsw;
public sealed class OrdinalTranslatedKnnCollector : KnnCollector
{
    private readonly KnnCollector @in;
    private readonly IntToIntFunction vectorOrdinalToDocId;
    public OrdinalTranslatedKnnCollector(KnnCollector @in, IntToIntFunction vectorOrdinalToDocId)
    {
        this.@in = @in;
        this.vectorOrdinalToDocId = vectorOrdinalToDocId;
    }

    public bool EarlyTerminated()
    {
        return @in.EarlyTerminated();
    }

    public void IncVisitedCount(int count)
    {
        @in.IncVisitedCount(count);
    }

    public long VisitedCount()
    {
        return @in.VisitedCount();
    }

    public long VisitLimit()
    {
        return @in.VisitLimit();
    }

    public int K()
    {
        return @in.K();
    }

    public bool Collect(int vectorId, float similarity)
    {
        return @in.Collect(vectorOrdinalToDocId.Apply(vectorId), similarity);
    }

    public float MinCompetitiveSimilarity()
    {
        return @in.MinCompetitiveSimilarity();
    }

    public TopDocs TopDocs()
    {
        TopDocs td = @in.TopDocs();
        return new TopDocs(new TotalHits(VisitedCount(), this.EarlyTerminated() ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : TotalHits.Relation.EQUAL_TO), td.scoreDocs);
    }
}