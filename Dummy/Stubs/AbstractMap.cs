
namespace System;
public class AbstractMap<T1, T2> :Dictionary<T1,T2>
{
    public Dictionary<T1,T2>.KeyCollection KeySet()
    {
        return Keys;
    }

    public void PutAll(IEnumerable<KeyValuePair<T1, T2>> c)
    {
        foreach (var kv in c)
        {
            this[kv.Key] = kv.Value;
        }
    }
    public void PutAll<TK>(IEnumerable<KeyValuePair<TK, T2>> c)
        where TK: T1
    {
        foreach(var kv in c)
        {
            this[(T1)kv.Key]= kv.Value;
        }
    }
}