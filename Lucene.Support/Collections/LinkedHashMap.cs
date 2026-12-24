namespace Lucene.Support;

public class LinkedHashMap<T1, T2> : Dictionary<T1, T2>
{
    public LinkedHashMap()
    {
    }

    public LinkedHashMap(IDictionary<T1, T2> services) : base(services)
    {
    }

    public HashSet<T1> KeySet()
    {
        return this.Keys.ToHashSet();
    }

    public override string ToString() => JavaText.FormatCollection(this);
}
