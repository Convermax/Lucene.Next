using Lucene.Index;

namespace Lucene.Internal.Tests;

/// <summary>
/// Access to <c>Lucene.Index</c> package internals exposed to the test framework.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public interface IIndexPackageAccess
{
    IndexReader.CacheKey NewCacheKey();
    void SetIndexWriterMaxDocs(int limit);
    IFieldInfosBuilder NewFieldInfosBuilder(string softDeletesFieldName, string parentFieldName);
    void CheckImpacts(Impacts impacts, int max);
    /// <summary>
    /// Public type exposing <see cref="FieldInfo"/> internal builders.
    /// </summary>
    public interface IFieldInfosBuilder
    {
        IFieldInfosBuilder Add(FieldInfo fi);
        FieldInfos Finish();
    }
}
