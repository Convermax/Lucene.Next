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
public abstract class SimpleCollector : Collector, LeafCollector
{
    public LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        DoSetNextReader(context);
        return this;
    }

    /// <summary>
    /// This method is called before collecting <code>context</code>.
    /// </summary>
    protected virtual void DoSetNextReader(LeafReaderContext context)
    {
    }

    public virtual void SetScorer(Scorable scorer)
    {
    }

    public abstract void Collect(int doc);
    public abstract Org.Apache.Lucene.Search.ScoreMode ScoreMode();
}