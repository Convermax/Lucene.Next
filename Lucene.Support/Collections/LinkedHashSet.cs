namespace Lucene.Support;

public class LinkedHashSet<T1> : HashSet<T1>
{
    public LinkedHashSet()
    {
    }

    public LinkedHashSet(ISet<T1> originalNames) : base(originalNames)
    {
    }

    public override string ToString() => JavaText.FormatCollection(this);
}
