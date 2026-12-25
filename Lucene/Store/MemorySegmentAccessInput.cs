namespace Lucene.Store;

/// <summary>
/// <para>
/// Provides access to the backing memory segment.
/// </para>
/// <para>
/// Expert API, allows access to the backing memory.
/// </para>
/// </summary>
public interface IMemorySegmentAccessInput : IRandomAccessInput, ICloneable
{
    /// <summary>
    /// Returns the memory segment for a given position and length, or null.
    /// </summary>
    MemorySegment SegmentSliceOrNull(long pos, long len);
    new IMemorySegmentAccessInput Clone();
}
