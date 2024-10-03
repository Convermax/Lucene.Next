

namespace System;
public class LinkedHashMap<T1, T2>:Dictionary<T1, T2>
{
    private Dictionary<T1, T2> services;
    private float v1;
    private bool v2;

    public LinkedHashMap()
    {
    }

    public LinkedHashMap(Dictionary<T1, T2> services)
    {
        this.services = services;
    }

    public LinkedHashMap(int capacity, float v1, bool v2) : base(capacity)
    {
        this.v1 = v1;
        this.v2 = v2;
    }

    public HashSet<T1> KeySet()
    {
        throw new NotImplementedException();
    }
}