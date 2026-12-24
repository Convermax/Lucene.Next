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

namespace Lucene.Queryparser.Flexible.Core.Config;

public abstract class AbstractQueryConfig
{
    private readonly Dictionary<ConfigurationKey<object>, object> configMap = new Dictionary();
    internal AbstractQueryConfig()
    {
    }

    /// <summary>
    /// Returns the value held by the given key.
    /// </summary>
    /// <param name = "<T>">the value's type</param>
    /// <param name = "key">the key, cannot be <code>null</code></param>
    /// <returns>the value held by the given key</returns>
    public virtual T Get<T>(ConfigurationKey<T> key)
    {
        if (key == null)
        {
            throw new ArgumentException("key must not be null!");
        }

        return (T)(this.configMap[key]);
    }

    /// <summary>
    /// Returns true if there is a value set with the given key, otherwise false.
    /// </summary>
    /// <param name = "<T>">the value's type</param>
    /// <param name = "key">the key, cannot be <code>null</code></param>
    /// <returns>true if there is a value set with the given key, otherwise false</returns>
    public virtual bool Has<T>(ConfigurationKey<T> key)
    {
        if (key == null)
        {
            throw new ArgumentException("key must not be null!");
        }

        return this.configMap.ContainsKey(key);
    }

    /// <summary>
    /// Sets a key and its value.
    /// </summary>
    /// <param name = "<T>">the value's type</param>
    /// <param name = "key">the key, cannot be <code>null</code></param>
    /// <param name = "value">value to set</param>
    public virtual void Set<T>(ConfigurationKey<T> key, T value)
    {
        if (key == null)
        {
            throw new ArgumentException("key must not be null!");
        }

        if (value == null)
        {
            Unset(key);
        }
        else
        {
            this.configMap.Put(key, value);
        }
    }

    /// <summary>
    /// Unsets the given key and its value.
    /// </summary>
    /// <param name = "<T>">the value's type</param>
    /// <param name = "key">the key</param>
    /// <returns>true if the key and value was set and removed, otherwise false</returns>
    public virtual bool Unset<T>(ConfigurationKey<T> key)
    {
        if (key == null)
        {
            throw new ArgumentException("key must not be null!");
        }

        return this.configMap.Remove(key) != null;
    }
}
