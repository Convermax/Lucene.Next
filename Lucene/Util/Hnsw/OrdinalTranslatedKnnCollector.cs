using Lucene.Search;

namespace Lucene.Util.Hnsw;

/// <summary>
/// Wraps a provided KnnCollector object, translating the provided vectorId ordinal to a documentId
/// </summary>
public sealed class OrdinalTranslatedKnnCollector : KnnCollector.Decorator
{
    private readonly IntToIntFunction vectorOrdinalToDocId;
    public OrdinalTranslatedKnnCollector(KnnCollector collector, IntToIntFunction vectorOrdinalToDocId) : base(collector)
    {
        this.vectorOrdinalToDocId = vectorOrdinalToDocId;
    }

    public override bool Collect(int vectorId, float similarity)
    {
        return base.Collect(vectorOrdinalToDocId(vectorId), similarity);
    }

    public override TopDocs TopDocs()
    {
        TopDocs td = base.TopDocs();
        return new TopDocs(new TotalHits(VisitedCount(), this.EarlyTerminated() ? TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO : TotalHits.Relation.EQUAL_TO), td.scoreDocs);
    }
}
