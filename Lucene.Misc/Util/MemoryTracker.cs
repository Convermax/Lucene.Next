namespace Lucene.Misc.Util;

public interface MemoryTracker
{
    void UpdateBytes(long bytes);
    long GetBytes();
}
