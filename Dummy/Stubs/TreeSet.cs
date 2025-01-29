
namespace System;
public class TreeSet<T1>: SortedSet<T1>
{
    private IComparer<T1> comparator;
    private TreeSet<T1> otherFreqNormPairs;
    private ICollection<T1> collection;

    public TreeSet()
    {
    }

    public TreeSet(IComparer<T1> comparator): base(comparator)
    {
        this.comparator = comparator;
    }

    public TreeSet(TreeSet<T1> otherFreqNormPairs)
    {
        this.otherFreqNormPairs = otherFreqNormPairs;
    }

    public TreeSet(ICollection<T1> collection)
    {
        this.collection = collection;
    }

    public void Add(T1 newEntry)
    {
        throw new NotImplementedException();
    }

    public void AddAll(TreeSet<T1> otherFreqNormPairs)
    {
        throw new NotImplementedException();
    }

    public T1 Ceiling(T1 newEntry)
    {
        throw new NotImplementedException();
    }

    public SortedSet<T1> HeadSet(T1 newEntry, bool v)
    {
        throw new NotImplementedException();
    }

    public bool IsEmpty()
    {
        throw new NotImplementedException();
    }

    public T1 PollFirst()
    {
        throw new NotImplementedException();
    }

    public T1 PollLast()
    {
        throw new NotImplementedException();
    }
}