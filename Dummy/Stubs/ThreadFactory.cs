namespace J2N;

public class ThreadFactory
{
    public virtual ThreadWrapper NewThread(Runnable r)
    {
        return new ThreadWrapper(r);
    }
}
