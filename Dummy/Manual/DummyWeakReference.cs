namespace J2N;

public class DummyWeakReference<T> : Reference<T>
{
    public DummyWeakReference(object v, object queue)
    {
    }

    public T Get()
    {
        throw new NotImplementedException();
    }
}
