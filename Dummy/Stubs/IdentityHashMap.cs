
namespace System;
public class IdentityHashMap<T1, T2> : Dictionary<T1, T2>
{
    private Dictionary<IDisposable, Exception> openFileHandles;

    public IdentityHashMap()
    {
        this.openFileHandles = openFileHandles;
    }
    public IdentityHashMap(Dictionary<IDisposable, Exception> openFileHandles)
    {
        this.openFileHandles = openFileHandles;
    }
}