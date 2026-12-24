namespace Lucene.Support;

public class Runtime
{
    public static Runtime GetRuntime() => new Runtime();

    public int AvailableProcessors() => Environment.ProcessorCount;

    public long FreeMemory() => GC.GetTotalMemory(false);

    public long TotalMemory() => GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
}
