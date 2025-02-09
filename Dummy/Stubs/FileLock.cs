namespace System;
public class FileLock : IDisposable
{
    private Action value;

    public FileLock(Action value)
    {
        this.value = value;
    }

    public void Dispose()
    {
    }

    public bool IsValid()
    {
        return true;
    }

    public void Release()
    {
        value();
    }
}