namespace Lucene.Support;

internal sealed class SynchronizedSet<T> : SynchronizedCollection<T>, ISet<T>
{
    private readonly ISet<T> set;

    public SynchronizedSet(ISet<T> set) : base(set)
    {
        this.set = set;
    }

    public new bool Add(T item)
    {
        lock (this)
        {
            return set.Add(item);
        }
    }

    public void ExceptWith(IEnumerable<T> other)
    {
        lock (this)
        {
            set.ExceptWith(other);
        }
    }

    public void IntersectWith(IEnumerable<T> other)
    {
        lock (this)
        {
            set.IntersectWith(other);
        }
    }

    public bool IsProperSubsetOf(IEnumerable<T> other)
    {
        lock (this)
        {
            return set.IsProperSubsetOf(other);
        }
    }

    public bool IsProperSupersetOf(IEnumerable<T> other)
    {
        lock (this)
        {
            return set.IsProperSupersetOf(other);
        }
    }

    public bool IsSubsetOf(IEnumerable<T> other)
    {
        lock (this)
        {
            return set.IsSubsetOf(other);
        }
    }

    public bool IsSupersetOf(IEnumerable<T> other)
    {
        lock (this)
        {
            return set.IsSupersetOf(other);
        }
    }

    public bool Overlaps(IEnumerable<T> other)
    {
        lock (this)
        {
            return set.Overlaps(other);
        }
    }

    public bool SetEquals(IEnumerable<T> other)
    {
        lock (this)
        {
            return set.SetEquals(other);
        }
    }

    public void SymmetricExceptWith(IEnumerable<T> other)
    {
        lock (this)
        {
            set.SymmetricExceptWith(other);
        }
    }

    public void UnionWith(IEnumerable<T> other)
    {
        lock (this)
        {
            set.UnionWith(other);
        }
    }

    public override bool Equals(object? obj)
    {
        lock (this)
        {
            return obj is not null && Objects.SetEquals(this, obj);
        }
    }

    public override int GetHashCode()
    {
        lock (this)
        {
            return Objects.SetHashCode(this);
        }
    }
}
