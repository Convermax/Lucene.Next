namespace Lucene.Support;

public class ThreadFactory
{
    public virtual ThreadWrapper NewThread(Action r)
    {
        return new ThreadWrapper(r);
    }
}
