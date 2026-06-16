using Lucene.Search;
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

namespace Lucene.Util.Hnsw;
public sealed class OrdinalTranslatedKnnCollector : KnnCollector.Decorator
{
    private readonly IntToIntFunction vectorOrdinalToDocId;
    public OrdinalTranslatedKnnCollector(KnnCollector collector, IntToIntFunction vectorOrdinalToDocId) : base(collector)
    {
        this.vectorOrdinalToDocId = vectorOrdinalToDocId;
    }

    public override bool Collect(int vectorId, float similarity)
    {
        return base.Collect(vectorOrdinalToDocId.Apply(vectorId), similarity);
    }

    public override TopDocs TopDocs()
    {
        TopDocs td = base.TopDocs();
        return new TopDocs(new TotalHits(VisitedCount(), this.EarlyTerminated() ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : TotalHits.Relation.EQUAL_TO), td.scoreDocs);
    }
}