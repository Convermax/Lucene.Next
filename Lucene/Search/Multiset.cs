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
using System.Collections;

namespace Lucene.Search;
public sealed class Multiset<T> : AbstractCollection<T>
{
    private readonly Dictionary<T, int> map = new Dictionary<T, int>();
    private int size;
    /// <summary>
    /// Create an empty {@link Multiset}.
    /// </summary>
    public Multiset() : base()
    {
    }

    public override IEnumerator<T> GetEnumerator()
    {
        IPeekableEnumerator<KeyValuePair<T, int>> mapIterator = map.EntrySet().GetEnumerator().AsPeekable();
        return new AnonymousIEnumerator(mapIterator);
    }

    private sealed class AnonymousIEnumerator : Java2CSAdapterIterator<T>, IEnumerator<T>
    {
        internal T current;
        internal int remaining;
        public override bool HasNext()
        {
            return remaining > 0 || mapIterator.HasNext();
        }

        public override T Next()
        {
            if (remaining == 0)
            {
                KeyValuePair<T, int> next = mapIterator.Next();
                current = next.GetKey();
                remaining = next.GetValue();
            }

            if (Asserts.Enabled && !(remaining > 0))
                throw new InvalidOperationException("remaining>0");
            remaining -= 1;
            return current;
        }

        private readonly IPeekableEnumerator<KeyValuePair<T, int>> mapIterator;
        public AnonymousIEnumerator(IPeekableEnumerator<KeyValuePair<T, int>> mapIterator)
        {
            this.mapIterator = mapIterator;
        }
    }

    public override int Size()
    {
        return size;
    }

    public override void Clear()
    {
        map.Clear();
        size = 0;
    }

    public override bool Add(T e)
    {
        map.Put(e, map.GetOrDefault(e, 0) + 1);
        size += 1;
        return true;
    }

    public override bool Remove(object o)
    {
        int? count = map.GetValueOrDefaultNullable((T)o);
        if (count == null)
        {
            return false;
        }
        else if (1 == count.Value)
        {
            map.Remove((T)o);
        }
        else
        {
            map.Put((T)(o), count.Value - 1);
        }

        size -= 1;
        return true;
    }

    public override bool Contains(object o)
    {
        return map.ContainsKey((T)o);
    }

    public override bool Equals(object obj)
    {
        if (obj == null || obj is not Multiset<T> that)
        {
            return false;
        }

        return size == that.size && CollectionUtils.Equals(map, that.map, (i, j) => i == j);
    }

    public override int GetHashCode()
    {
        int mapHash = 0;
        foreach (KeyValuePair<T, int> entry in map)
        {
            mapHash += entry.Key.GetHashCode() ^ entry.Value;
        }

        return 31 * GetType().GetHashCode() + mapHash;
    }
}