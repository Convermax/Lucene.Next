namespace Lucene.Misc.Util;

/// <summary>
/// Tracks dynamic allocations/deallocations of memory for transient objects
/// </summary>
public interface MemoryTracker
{
    void UpdateBytes(long bytes);
    long GetBytes();
}
