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
using System.Runtime.CompilerServices;
using Lucene.Search;

namespace Lucene.Util;
public sealed class WeakIdentityMap<K, V>
    where V: class
{
    private readonly ReferenceQueue<IdentityWeakReference> queue = new ReferenceQueue<IdentityWeakReference>();
    private readonly IDictionary<IdentityWeakReference, V> backingStore;
    private readonly bool reapOnRead;
    /// <summary>
    /// Creates a new {@code WeakIdentityMap} based on a non-synchronized {@link HashMap}. The map <a 
    ///href="#reapInfo">cleans up the reference queue on every read operation</a>.
    /// </summary>
    public static WeakIdentityMap<K, V> NewHashMap<K, V>()
        where V : class
    {
        return NewHashMap<K, V>(true);
    }

    /// <summary>
    /// Creates a new {@code WeakIdentityMap} based on a non-synchronized {@link HashMap}.
    /// </summary>
    /// <param name = "reapOnRead">controls if the map <a href="#reapInfo">cleans up the reference queue on
    ///     every read operation</a>.</param>
    public static WeakIdentityMap<K, V> NewHashMap<K, V>(bool reapOnRead)
        where V : class
    {
        return new WeakIdentityMap<K, V>(new Dictionary<WeakIdentityMap<K, V>.IdentityWeakReference, V>(), reapOnRead);
    }

    /// <summary>
    /// Creates a new {@code WeakIdentityMap} based on a {@link ConcurrentHashMap}. The map <a 
    ///href="#reapInfo">cleans up the reference queue on every read operation</a>.
    /// </summary>
    public static WeakIdentityMap<K, V> NewConcurrentHashMap<K, V>()
        where V : class
    {
        return NewConcurrentHashMap<K, V>(true);
    }

    /// <summary>
    /// Creates a new {@code WeakIdentityMap} based on a {@link ConcurrentHashMap}.
    /// </summary>
    /// <param name = "reapOnRead">controls if the map <a href="#reapInfo">cleans up the reference queue on
    ///     every read operation</a>.</param>
    public static WeakIdentityMap<K, V> NewConcurrentHashMap<K, V>(bool reapOnRead)
        where V : class
    {
        return new WeakIdentityMap<K, V>(new ConcurrentDictionary<WeakIdentityMap<K, V>.IdentityWeakReference, V>(), reapOnRead);
    }

    /// <summary>
    /// Private only constructor, to create use the static factory methods.
    /// </summary>
    private WeakIdentityMap(IDictionary<IdentityWeakReference, V> backingStore, bool reapOnRead)
    {
        this.backingStore = backingStore;
        this.reapOnRead = reapOnRead;
    }

    /// <summary>
    /// Removes all of the mappings from this map.
    /// </summary>
    public void Clear()
    {
        backingStore.Clear();
        Reap();
    }

    /// <summary>
    /// Returns {@code true} if this map contains a mapping for the specified key.
    /// </summary>
    public bool ContainsKey(object key)
    {
        if (reapOnRead)
            Reap();
        return backingStore.ContainsKey(new IdentityWeakReference(key, null));
    }

    /// <summary>
    /// Returns the value to which the specified key is mapped.
    /// </summary>
    public V Get(object key)
    {
        if (reapOnRead)
            Reap();
        return backingStore.GetValueOrDefault(new IdentityWeakReference(key, null));
    }

    /// <summary>
    /// Associates the specified value with the specified key in this map. If the map previously
    /// contained a mapping for this key, the old value is replaced.
    /// </summary>
    public V Put(K key, V value)
    {
        Reap();
        return backingStore.Put(new IdentityWeakReference(key, queue), value);
    }

    /// <summary>
    /// Returns {@code true} if this map contains no key-value mappings.
    /// </summary>
    public bool IsEmpty()
    {
        return Size() == 0;
    }

    /// <summary>
    /// Removes the mapping for a key from this weak hash map if it is present. Returns the value to
    /// which this map previously associated the key, or {@code null} if the map contained no mapping
    /// for the key. A return value of {@code null} does not necessarily indicate that the map
    /// contained.
    /// </summary>
    public V Remove(object key)
    {
        Reap();
        return backingStore.RemoveAt(new IdentityWeakReference(key, null));
    }

    /// <summary>
    /// Returns the number of key-value mappings in this map. This result is a snapshot, and may not
    /// reflect unprocessed entries that will be removed before next attempted access because they are
    /// no longer referenced.
    /// </summary>
    public int Size()
    {
        if (backingStore.IsEmpty())
            return 0;
        if (reapOnRead)
            Reap();
        return backingStore.Count;
    }

    /// <summary>
    /// Returns an iterator over all weak keys of this map. Keys already garbage collected will not be
    /// returned. This Iterator does not support removals.
    /// </summary>
    public IPeekableEnumerator<K> KeyIterator()
    {
        Reap();
        IEnumerator<IdentityWeakReference> iterator = backingStore.KeySet().GetEnumerator();
        // IMPORTANT: Don't use oal.util.FilterIterator here:
        // We need *strong* reference to current key after setNext()!!!
        return new AnonymousIEnumerator(iterator, backingStore);
    }

    private sealed class AnonymousIEnumerator : IEnumerator
    {
        // holds strong reference to next element in backing iterator:
        private object next = null;
        // the backing iterator was already consumed:
        private bool nextIsSet = false;
        public override bool HasNext()
        {
            return nextIsSet || SetNext();
        }

        public override K Next()
        {
            if (!HasNext())
            {
                throw new NoSuchElementException();
            }

            if (!(nextIsSet))
                throw new InvalidOperationException("nextIsSet");
            try
            {
                return (K)(next);
            }
            finally
            {
                // release strong reference and invalidate current value:
                nextIsSet = false;
                next = null;
            }
        }

        public void Remove()
        {
            throw new NotSupportedException();
        }

        private bool SetNext()
        {
            if (!(!nextIsSet))
                throw new InvalidOperationException("!nextIsSet");
            List<IdentityWeakReference> toRemove = new List<IdentityWeakReference>();

            while (iterator.MoveNext())
            {
                var val = iterator.Current;
                next = val.Get();
                if (next == null)
                {
                    // the key was already GCed, we can remove it from backing map:
                    //iterator.Remove();
                    toRemove.Add(val);
                }
                else
                {
                    // unfold "null" special value:
                    if (next == NULL)
                    {
                        next = null;
                    }

                    foreach (var item in toRemove)
                    {
                        backingStore.Remove(item);
                    }

                    return nextIsSet = true;
                }
            }

            foreach (var item in toRemove)
            {
                backingStore.Remove(item);
            }
            return false;
        }

        private readonly IEnumerator<IdentityWeakReference> iterator;
        private readonly IDictionary<IdentityWeakReference, V> backingStore;

        public AnonymousIEnumerator(IEnumerator<IdentityWeakReference> iterator, IDictionary<IdentityWeakReference, V> backingStore)
        {
            this.iterator = iterator;
            this.backingStore = backingStore;
        }
    }

    /// <summary>
    /// Returns an iterator over all values of this map. This iterator may return values whose key is
    /// already garbage collected while iterator is consumed, especially if {@code reapOnRead} is
    /// {@code false}.
    /// </summary>
    public IEnumerator<V> ValueIterator()
    {
        if (reapOnRead)
            Reap();
        return backingStore.Values().GetEnumerator();
    }

    /// <summary>
    /// This method manually cleans up the reference queue to remove all garbage collected key/value
    /// pairs from the map. Calling this method is not needed if {@code reapOnRead = true}. Otherwise
    /// it might be a good idea to call this method when there is spare time (e.g. from a background
    /// thread).
    /// </summary>
    /// <remarks>@see<a href="#reapInfo">Information about the <code>reapOnRead</code> setting</a></remarks>
    public void Reap()
    {
        IdentityWeakReference zombie;
        while ((zombie = queue.Poll()) != null)
        {
            backingStore.Remove(zombie);
        }
    }

    // we keep a hard reference to our NULL key, so map supports null keys that never get GCed:
    internal static readonly object NULL = new object ();
    private sealed class IdentityWeakReference : DummyWeakReference<V>
    {
        private readonly int hash;
        internal IdentityWeakReference(object obj, ReferenceQueue<IdentityWeakReference> queue) : base(obj == null ? NULL : obj, queue)
        {
            hash = RuntimeHelpers.GetHashCode(obj);
        }

        public override int GetHashCode()
        {
            return hash;
        }

        public override bool Equals(object o)
        {
            if (this == o)
            {
                return true;
            }

            if (o is IdentityWeakReference @ref)
            {
                if (this.Get() == @ref.Get())
                {
                    return true;
                }
            }

            return false;
        }
    }

    public V this[object key]
    {
        get
        {
            return Get(key);
        }
    }
}