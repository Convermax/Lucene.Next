using Lucene.Index;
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

namespace Lucene.Search;
public interface CollectorManager<C, out T>
{
    /// <summary>
    /// Return a new {@link Collector}. This must return a different instance on each call.
    /// </summary>
    C NewCollector();
    /// <summary>
    /// Reduce the results of individual collectors into a meaningful result. For instance a {@link
    /// TopDocsCollector} would compute the {@link TopDocsCollector#topDocs() top docs} of each
    /// collector and then merge them using {@link TopDocs#merge(int, TopDocs[])}. This method must be
    /// called after collection is finished on all provided collectors.
    /// </summary>
    T Reduce(ICollection<C> collectors);
}