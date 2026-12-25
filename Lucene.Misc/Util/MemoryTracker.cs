namespace Lucene.Misc.Util;

/// <summary>
/// Tracks dynamic allocations/deallocations of memory for transient objects
/// </summary>
public interface IMemoryTracker
{
    void UpdateBytes(long bytes);
    long Bytes { get; }
}
