
namespace System.Threading;
public class Runtime
{
    public static Runtime GetRuntime()
    {
        return new Runtime();
    }

    public int AvailableProcessors()
    {
        return Environment.ProcessorCount;
    }

    public void Halt(int v)
    {
        throw new NotImplementedException();
    }
}