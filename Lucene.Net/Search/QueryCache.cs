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
public interface QueryCache
{
    /// <summary>
    /// Return a wrapper around the provided <code>weight</code> that will cache matching docs
    /// per-segment accordingly to the given <code>policy</code>. NOTE: The returned weight will only
    /// be equivalent if scores are not needed.
    /// </summary>
    /// <remarks>@seeCollector#scoreMode()</remarks>
    Weight DoCache(Weight weight, QueryCachingPolicy policy);
}