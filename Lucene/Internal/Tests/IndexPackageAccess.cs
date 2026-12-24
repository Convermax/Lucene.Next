using Lucene.Index;

namespace Lucene.Internal.Tests;

public interface IndexPackageAccess
{
    IndexReader.CacheKey NewCacheKey();
    void SetIndexWriterMaxDocs(int limit);
    FieldInfosBuilder NewFieldInfosBuilder(string softDeletesFieldName, string parentFieldName);
    void CheckImpacts(Impacts impacts, int max);
    /// <summary>
    /// Public type exposing {@link FieldInfo} internal builders.
    /// </summary>
    public interface FieldInfosBuilder
    {
        FieldInfosBuilder Add(FieldInfo fi);
        FieldInfos Finish();
    }
}
