namespace Lucene.Store;

/// <summary>
/// <para>
/// A FlushInfo provides information required for a FLUSH context. It is used as part of an <see cref="IOContext"/> in case of FLUSH context.
/// </para>
/// <para>
/// These values are only estimates and are not the actual values.
/// </para>
/// </summary>
public record FlushInfo(int NumDocs, long EstimatedSegmentSize)
{
}
