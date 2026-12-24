namespace Lucene.Support;

public class JavaWeakReference<T> : Reference<T>
{
    public JavaWeakReference(object v, object queue)
    {
    }

    public T Get()
    {
        throw new NotImplementedException();
    }
}
