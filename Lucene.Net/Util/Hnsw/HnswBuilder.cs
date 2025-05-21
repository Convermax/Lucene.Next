using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Hnsw;
public interface HnswBuilder
{
    /// <summary>
    /// Adds all nodes to the graph up to the provided {@code maxOrd}.
    /// </summary>
    /// <param name = "maxOrd">The maximum ordinal (excluded) of the nodes to be added.</param>
    OnHeapHnswGraph Build(int maxOrd);
    /// <summary>
    /// Inserts a doc with vector value to the graph
    /// </summary>
    void AddGraphNode(int node);
    /// <summary>
    /// Set info-stream to output debugging information
    /// </summary>
    void SetInfoStream(InfoStream infoStream);
    OnHeapHnswGraph GetGraph();
    /// <summary>
    /// Once this method is called no further updates to the graph are accepted (addGraphNode will
    /// throw IllegalStateException). Final modifications to the graph (eg patching up disconnected
    /// components, re-ordering node ids for better delta compression) may be triggered, so callers
    /// should expect this call to take some time.
    /// </summary>
    OnHeapHnswGraph GetCompletedGraph();
}