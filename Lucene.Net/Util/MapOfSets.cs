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
public class MapOfSets<K, V>
{
    private readonly Dictionary<K, HashSet<V>> theMap;
    /// <summary>
    /// </summary>
    /// <param name = "m">the backing store for this object</param>
    public MapOfSets(Dictionary<K, HashSet<V>> m)
    {
        theMap = m;
    }

    /// <summary>
    /// </summary>
    /// <returns>direct access to the map backing this object.</returns>
    public virtual Dictionary<K, HashSet<V>> GetMap()
    {
        return theMap;
    }

    /// <summary>
    /// Adds val to the Set associated with key in the Map. If key is not already in the map, a new Set
    /// will first be created.
    /// </summary>
    /// <returns>the size of the Set associated with key once val is added to it.</returns>
    public virtual int Put(K key, V val)
    {
        HashSet<V> theSet = theMap.ComputeIfAbsent(key, ((k) => new HashSet(23)));
        theSet.Add(val);
        return theSet.Count;
    }

    /// <summary>
    /// Adds multiple vals to the Set associated with key in the Map. If key is not already in the map,
    /// a new Set will first be created.
    /// </summary>
    /// <returns>the size of the Set associated with key once val is added to it.</returns>
    public virtual int PutAll(K key, Collection<V> vals)
    {
        HashSet<V> theSet = theMap.ComputeIfAbsent(key, ((k) => new HashSet(23)));
        theSet.AddAll(vals);
        return theSet.Count;
    }
}