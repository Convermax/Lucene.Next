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

namespace Org.Apache.Lucene.Util;
public sealed class WeakIdentityMap<K, V>
{
    private readonly ReferenceQueue<object> queue = new ReferenceQueue();
    private readonly Dictionary<IdentityWeakReference, V> backingStore;
    private readonly bool reapOnRead;
    /// <summary>
    /// Creates a new {@code WeakIdentityMap} based on a non-synchronized {@link HashMap}. The map <a 
    ///href="#reapInfo">cleans up the reference queue on every read operation</a>.
    /// </summary>
    public static WeakIdentityMap<K, V> NewHashMap<K, V>()
    {
        return NewHashMap(true);
    }

    /// <summary>
    /// Creates a new {@code WeakIdentityMap} based on a non-synchronized {@link HashMap}.
    /// </summary>
    /// <param name = "reapOnRead">controls if the map <a href="#reapInfo">cleans up the reference queue on
    ///     every read operation</a>.</param>
    public static WeakIdentityMap<K, V> NewHashMap<K, V>(bool reapOnRead)
    {
        return new WeakIdentityMap(new Dictionary<IdentityWeakReference, V>(), reapOnRead);
    }

    /// <summary>
    /// Creates a new {@code WeakIdentityMap} based on a {@link ConcurrentHashMap}. The map <a 
    ///href="#reapInfo">cleans up the reference queue on every read operation</a>.
    /// </summary>
    public static WeakIdentityMap<K, V> NewConcurrentHashMap<K, V>()
    {
        return NewConcurrentHashMap(true);
    }

    /// <summary>
    /// Creates a new {@code WeakIdentityMap} based on a {@link ConcurrentHashMap}.
    /// </summary>
    /// <param name = "reapOnRead">controls if the map <a href="#reapInfo">cleans up the reference queue on
    ///     every read operation</a>.</param>
    public static WeakIdentityMap<K, V> NewConcurrentHashMap<K, V>(bool reapOnRead)
    {
        return new WeakIdentityMap(new ConcurrentDictionary<IdentityWeakReference, V>(), reapOnRead);
    }

    /// <summary>
    /// Private only constructor, to create use the static factory methods.
    /// </summary>
    private WeakIdentityMap(Dictionary<IdentityWeakReference, V> backingStore, bool reapOnRead)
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
        return backingStore[new IdentityWeakReference(key, null)];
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
        return backingStore.Remove(new IdentityWeakReference(key, null));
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
    public IEnumerator<K> KeyIterator()
    {
        Reap();
        IEnumerator<IdentityWeakReference> iterator = backingStore.KeySet().GetEnumerator();
        // IMPORTANT: Don't use oal.util.FilterIterator here:
        // We need *strong* reference to current key after setNext()!!!
        return new AnonymousIEnumerator(iterator);
    }

    private sealed class AnonymousIEnumerator : IEnumerator<K>
    {
        // holds strong reference to next element in backing iterator:
        private object next = null;
        // the backing iterator was already consumed:
        private bool nextIsSet = false;
        public bool HasNext()
        {
            return nextIsSet || SetNext();
        }

        public K Next()
        {
            if (!HasNext())
            {
                throw new NoSuchElementException();
            }

            if (!(nextIsSet))
                Debug.Fail("nextIsSet");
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
                Debug.Fail("!nextIsSet");
            while (iterator.HasNext())
            {
                next = iterator.Next().Get();
                if (next == null)
                {
                    // the key was already GCed, we can remove it from backing map:
                    iterator.Remove();
                }
                else
                {
                    // unfold "null" special value:
                    if (next == NULL)
                    {
                        next = null;
                    }

                    return nextIsSet = true;
                }
            }

            return false;
        }

        K System.Collections.Generic.IEnumerator<K>.Current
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

        private readonly IEnumerator<IdentityWeakReference> iterator;
        public AnonymousIEnumerator(IEnumerator<IdentityWeakReference> iterator)
        {
            this.iterator = iterator;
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
        Reference<object> zombie;
        while ((zombie = queue.Poll()) != null)
        {
            backingStore.Remove(zombie);
        }
    }

    // we keep a hard reference to our NULL key, so map supports null keys that never get GCed:
    internal static readonly object NULL = new object ();
    private sealed class IdentityWeakReference : WeakReference<object>
    {
        private readonly int hash;
        internal IdentityWeakReference(object obj, ReferenceQueue<object> queue) : base(obj == null ? NULL : obj, queue)
        {
            hash = System.IdentityHashCode(obj);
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

            if (o is IdentityWeakReference)
            {
                IdentityWeakReference @ref = (IdentityWeakReference)(o);
                if (this.Get() == @ref.Get())
                {
                    return true;
                }
            }

            return false;
        }
    }

    public string this[object key]
    {
        get
        {
            return Get(key);
        }
    }
}