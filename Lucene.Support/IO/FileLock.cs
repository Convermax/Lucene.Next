namespace Lucene.Support;

public class FileLock : IDisposable
{
    private Action value;

    public FileLock(Action value)
    {
        this.value = value;
    }

    private bool released;
    internal Func<bool>? ChannelOpen;
    internal long Position;
    internal long Size = long.MaxValue;
    internal bool Shared;

    public void Dispose()
    {
        Release();
    }

    public bool IsValid()
    {
        return !released && (ChannelOpen?.Invoke() ?? true);
    }

    public void Release()
    {
        if (released)
            return;
        value();
        released = true;
    }

    public override string ToString()
    {
        return $"{GetType().FullName}[{Position}:{Size} {(Shared ? "shared" : "exclusive")} {(IsValid() ? "valid" : "invalid")}]";
    }
}
