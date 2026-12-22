namespace System.Threading;

public class Runtime
{
    public sealed class RuntimeVersion
    {
        public int Feature() => Environment.Version.Major;
    }

    public static Runtime GetRuntime() => new Runtime();

    public static RuntimeVersion Version() => new RuntimeVersion();

    public int AvailableProcessors() => Environment.ProcessorCount;

    public long FreeMemory() => GC.GetTotalMemory(false);

    public long TotalMemory() => GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;

    public void Halt(int v)
    {
        throw new NotImplementedException();
    }
}
