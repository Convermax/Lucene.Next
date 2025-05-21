using Org.Apache.Lucene.Util.Hnsw;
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

namespace Org.Apache.Lucene.Codecs.Hnsw;
public interface HnswGraphProvider
{
    /// <summary>
    /// Return the stored HnswGraph for the given field.
    /// </summary>
    /// <param name = "field">the field containing the graph</param>
    /// <returns>the HnswGraph for the given field if found</returns>
    /// <exception cref = "IOException">when reading potentially off-heap graph fails</exception>
    HnswGraph GetGraph(string field);
}