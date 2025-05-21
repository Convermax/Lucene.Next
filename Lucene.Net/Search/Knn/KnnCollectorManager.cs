using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Search.Knn;
public interface KnnCollectorManager
{
    /// <summary>
    /// Return a new {@link KnnCollector} instance.
    /// </summary>
    /// <param name = "visitedLimit">the maximum number of nodes that the search is allowed to visit</param>
    /// <param name = "context">the leaf reader context</param>
    KnnCollector NewCollector(int visitedLimit, LeafReaderContext context);
}