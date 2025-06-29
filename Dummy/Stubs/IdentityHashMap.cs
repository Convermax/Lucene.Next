
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

namespace System;
public class IdentityHashMap<T1, T2> : Dictionary<T1, T2>
{
    class IdentityHashMapComparer : IEqualityComparer<T1>
    {
        public bool Equals(T1? x, T1? y)
        {
            return Object.Equals(x, y);
        }

        public int GetHashCode([DisallowNull] T1 obj)
        {
            return RuntimeHelpers.GetHashCode(obj);
        }
    }
    public IdentityHashMap(): base(new IdentityHashMapComparer())
    {
    }
    public IdentityHashMap(int count):base(count, new IdentityHashMapComparer())
    {
    }
    public IdentityHashMap(Dictionary<T1, T2> openFileHandles):base(openFileHandles, new IdentityHashMapComparer())
    {
    }
}