using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public sealed class Multiset<T> : AbstractCollection<T>
{
    private readonly Dictionary<T, int> map = new Dictionary();
    private int size;
    /// <summary>
    /// Create an empty {@link Multiset}.
    /// </summary>
    public Multiset() : base()
    {
    }

    public IEnumerator<T> GetEnumerator()
    {
        IEnumerator<KeyValuePair<T, int>> mapIterator = map.EntrySet().GetEnumerator();
        return new AnonymousIEnumerator(mapIterator);
    }

    private sealed class AnonymousIEnumerator : IEnumerator<T>
    {
        internal T current;
        internal int remaining;
        public bool HasNext()
        {
            return remaining > 0 || mapIterator.HasNext();
        }

        public T Next()
        {
            if (remaining == 0)
            {
                KeyValuePair<T, int> next = mapIterator.Next();
                current = next.GetKey();
                remaining = next.GetValue();
            }

            if (!(remaining > 0))
                Debug.Fail("remaining>0");
            remaining -= 1;
            return current;
        }

        T System.Collections.Generic.IEnumerator<T>.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public void Reset()
        {
            throw new NotImplementedException();
        }

        object System.Collections.IEnumerator.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }

        private readonly IEnumerator<KeyValuePair<T, int>> mapIterator;
        public AnonymousIEnumerator(IEnumerator<KeyValuePair<T, int>> mapIterator)
        {
            this.mapIterator = mapIterator;
        }
    }

    public int Size()
    {
        return size;
    }

    public void Clear()
    {
        map.Clear();
        size = 0;
    }

    public bool Add(T e)
    {
        map.Put(e, map.GetOrDefault(e, 0) + 1);
        size += 1;
        return true;
    }

    public bool Remove(object o)
    {
        int count = map[o];
        if (count == null)
        {
            return false;
        }
        else if (1 == count.IntValue())
        {
            map.Remove(o);
        }
        else
        {
            map.Put((T)(o), count - 1);
        }

        size -= 1;
        return true;
    }

    public bool Contains(object o)
    {
        return map.ContainsKey(o);
    }

    public override bool Equals(object obj)
    {
        if (obj == null || obj.GetType() != GetType())
        {
            return false;
        }

        Multiset<object> that = (Multiset<object>)(obj);
        return size == that.size && map.Equals(that.map);
    }

    public override int GetHashCode()
    {
        return 31 * GetType().GetHashCode() + map.GetHashCode();
    }
}