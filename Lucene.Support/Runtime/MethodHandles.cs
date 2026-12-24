namespace Lucene.Support;

public class MethodHandles
{
    public static VarHandle<T> ByteArrayViewVarHandle<T>(ByteOrder order)
        where T : unmanaged
    {
        return new VarHandle<T>(order);
    }
}
