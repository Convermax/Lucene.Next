using Org.Apache.Lucene.Index;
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
public interface Collector
{
    /// <summary>
    /// Create a new {@link LeafCollector collector} to collect the given context.
    /// </summary>
    /// <param name = "context">next atomic reader context</param>
    LeafCollector GetLeafCollector(LeafReaderContext context);
    /// <summary>
    /// Indicates what features are required from the scorer.
    /// </summary>
    ScoreMode ScoreMode();
    /// <summary>
    /// Set the {@link Weight} that will be used to produce scorers that will feed {@link
    /// LeafCollector}s. This is typically useful to have access to {@link Weight#count} from {@link
    /// Collector#getLeafCollector}.
    /// </summary>
    void SetWeight(Weight weight)
    {
    }
}