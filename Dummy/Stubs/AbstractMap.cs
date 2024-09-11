
namespace System;
public class AbstractMap<T1, T2> :Dictionary<T1,T2>
{
    public HashSet<T1> KeySet()
    {
        throw new NotImplementedException();
    }

    public void PutAll(Dictionary<T1, T2> c)
    {
        throw new NotImplementedException();
    }
}