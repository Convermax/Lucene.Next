namespace Lucene.Support;

internal sealed class SynchronizedList<T> : SynchronizedCollection<T>, IList<T>
{
    private readonly IList<T> list;

    public SynchronizedList(IList<T> list) : base(list)
    {
        this.list = list;
    }

    public T this[int index]
    {
        get
        {
            lock (this)
            {
                return list[index];
            }
        }
        set
        {
            lock (this)
            {
                list[index] = value;
            }
        }
    }

    public int IndexOf(T item)
    {
        lock (this)
        {
            return list.IndexOf(item);
        }
    }

    public void Insert(int index, T item)
    {
        lock (this)
        {
            list.Insert(index, item);
        }
    }

    public void RemoveAt(int index)
    {
        lock (this)
        {
            list.RemoveAt(index);
        }
    }

    public override bool Equals(object? obj)
    {
        lock (this)
        {
            return obj is not null && Objects.ListEquals(this, obj);
        }
    }

    public override int GetHashCode()
    {
        lock (this)
        {
            return Objects.ListHashCode(this);
        }
    }
}
