namespace Lucene.Support;

public class FileLock : IDisposable
{
    private Action value;

    public FileLock(Action value)
    {
        this.value = value;
    }

    private bool released;

    public void Dispose()
    {
        Release();
    }

    public bool IsValid()
    {
        return !released;
    }

    public void Release()
    {
        if (released)
            return;
        value();
        released = true;
    }
}
