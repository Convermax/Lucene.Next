namespace Lucene.Support;

public class SecurityManager
{
    public void CheckExit(int status)
    {
        throw new NotImplementedException();
    }

    public ThreadGroup GetThreadGroup()
    {
        return new ThreadGroup();
    }
}
