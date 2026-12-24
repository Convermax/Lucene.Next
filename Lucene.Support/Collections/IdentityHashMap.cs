using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace Lucene.Support;

public class IdentityHashMap<T1, T2> : Dictionary<T1, T2>, Objects.IIdentityMap
{
    class IdentityHashMapComparer : IEqualityComparer<T1>
    {
        public bool Equals(T1? x, T1? y)
        {
            return Object.ReferenceEquals(x, y);
        }

        public int GetHashCode([DisallowNull] T1 obj)
        {
            return RuntimeHelpers.GetHashCode(obj);
        }
    }

    public IdentityHashMap() : base(new IdentityHashMapComparer())
    {
    }

    public IdentityHashMap(int count) : base(count, new IdentityHashMapComparer())
    {
    }

    public IdentityHashMap(IDictionary<T1, T2> openFileHandles) : base(openFileHandles, new IdentityHashMapComparer())
    {
    }

    public override bool Equals(object? obj)
    {
        if (ReferenceEquals(this, obj))
            return true;
        if (obj is not IDictionary<T1, T2> other || Count != other.Count)
            return false;
        foreach (var kv in this)
        {
            if (!other.TryGetValue(kv.Key, out var otherVal) || !ReferenceEquals(kv.Value, otherVal))
                return false;
        }
        return true;
    }

    public override int GetHashCode()
    {
        int hash = 0;
        foreach (var kv in this)
            hash += RuntimeHelpers.GetHashCode(kv.Key) ^ RuntimeHelpers.GetHashCode(kv.Value);
        return hash;
    }

    public override string ToString() => JavaText.FormatCollection(this);
}
