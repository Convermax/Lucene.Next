

namespace System;
public class LinkedHashMap<T1, T2>:Dictionary<T1, T2>
{
    private Dictionary<T1, T2> services;

    public LinkedHashMap(Dictionary<T1, T2> services)
    {
        this.services = services;
    }

    public HashSet<T1> KeySet()
    {
        throw new NotImplementedException();
    }
}