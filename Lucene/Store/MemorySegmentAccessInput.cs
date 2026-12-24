namespace Lucene.Store;

public interface MemorySegmentAccessInput : RandomAccessInput, ICloneable
{
    /// <summary>
    /// Returns the memory segment for a given position and length, or null.
    /// </summary>
    MemorySegment SegmentSliceOrNull(long pos, long len);
    new MemorySegmentAccessInput Clone();
}
