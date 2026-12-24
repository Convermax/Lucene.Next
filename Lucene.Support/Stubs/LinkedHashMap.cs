namespace Lucene.Support;

public class LinkedHashMap<T1, T2> : Dictionary<T1, T2>
{
    private float v1;
    private bool v2;

    public LinkedHashMap()
    {
    }

    public LinkedHashMap(IDictionary<T1, T2> services) : base(services)
    {
    }

    public LinkedHashMap(int capacity, float v1, bool v2) : base(capacity)
    {
        this.v1 = v1;
        this.v2 = v2;
    }

    public HashSet<T1> KeySet()
    {
        return this.Keys.ToHashSet();
    }
}
