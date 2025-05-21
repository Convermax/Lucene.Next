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
public abstract class FilterCollector : Collector
{
    protected readonly Collector @in;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public FilterCollector(Collector @in)
    {
        this.@in = @in;
    }

    public virtual LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        return @in.GetLeafCollector(context);
    }

    public virtual void SetWeight(Weight weight)
    {
        @in.SetWeight(weight);
    }

    public override string ToString()
    {
        return GetType().GetSimpleName() + "(" + @in + ")";
    }

    public virtual ScoreMode ScoreMode()
    {
        return @in.ScoreMode();
    }
}