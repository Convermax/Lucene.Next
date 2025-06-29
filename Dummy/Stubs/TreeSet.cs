
namespace System;
public class TreeSet<T1>: SortedSet<T1>
{
    public TreeSet()
    {
    }

    public TreeSet(IComparer<T1> comparator): base(comparator)
    {
    }

    public TreeSet(IEnumerable<T1> collection)
    {
        foreach(var item in collection)
        {
            Add(item);
        }
    }
    public TreeSet(TreeSet<T1> collection): base(collection.Comparer)
    {
        foreach (var item in collection)
        {
            Add(item);
        }
    }

    public void AddAll(TreeSet<T1> collection)
    {
        foreach (var item in collection)
        {
            Add(item);
        }
    }

    public T1 Ceiling(T1 newEntry)
    {
        var res = this.SkipWhile(v => this.Comparer.Compare(v, newEntry) < 0).FirstOrDefault();
        return res;
    }

    public IReadOnlySet<T1> HeadSet(T1 newEntry, bool inclusive)
    {
        var res = new SortedSet<T1>(this.TakeWhile(v =>
        {

            var result = this.Comparer.Compare(v, newEntry);
            if (inclusive)
            {
                return result <= 0;
            }
            else
            {
                return result < 0;
            }
        }), this.Comparer);
        return res;
    }

    public bool IsEmpty()
    {
        return this.Count == 0;
    }

    public T1 PollFirst()
    {
        var value = Min;
        this.Remove(value);
        return value;
    }

    public T1 PollLast()
    {
        var value = Max;
        this.Remove(value);
        return value;
    }

    public T1 Last()
    {
        throw new NotImplementedException();
    }
}