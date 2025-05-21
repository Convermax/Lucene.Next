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
public interface QueryCachingPolicy
{
    /// <summary>
    /// Callback that is called every time that a cached filter is used. This is typically useful if
    /// the policy wants to track usage statistics in order to make decisions.
    /// </summary>
    void OnUse(Query query);
    /// <summary>
    /// Whether the given {@link Query} is worth caching. This method will be called by the {@link
    /// QueryCache} to know whether to cache. It will first attempt to load a {@link DocIdSet} from the
    /// cache. If it is not cached yet and this method returns <code>true</code> then a cache entry
    /// will be generated. Otherwise an uncached scorer will be returned.
    /// </summary>
    bool ShouldCache(Query query);
}