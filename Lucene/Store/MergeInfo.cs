namespace Lucene.Store;

/// <summary>
/// <para>
/// A MergeInfo provides information required for a MERGE context. It is used as part of an <see cref="IOContext"/> in case of MERGE context.
/// </para>
/// <para>
/// These values are only estimates and are not the actual values.
/// </para>
/// </summary>
public record MergeInfo(int totalMaxDoc, long estimatedMergeBytes, bool isExternal, int mergeMaxNumSegments)
{
}
