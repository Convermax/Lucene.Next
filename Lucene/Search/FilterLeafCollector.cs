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
/// <summary>
/// {@link LeafCollector} delegator.
/// 
/// <p>This collector inherits the default batch collection behavior from {@link LeafCollector},
/// which decomposes batches through {@link #collect(int)}. This preserves per-document behavior for
/// subclasses that override {@link #collect(int)}. Subclasses that only delegate and want to
/// preserve bulk-collection optimizations may override {@link #collect(DocIdStream)} and {@link
/// #collectRange(int, int)} to forward directly to the wrapped collector.
/// </summary>
/// <remarks>@lucene.experimental</remarks>
public abstract class FilterLeafCollector : LeafCollector
{
    protected readonly LeafCollector @in;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public FilterLeafCollector(LeafCollector @in)
    {
        this.@in = @in;
    }

    public virtual void SetScorer(Scorable scorer)
    {
        @in.SetScorer(scorer);
    }

    public virtual void Collect(int doc)
    {
        @in.Collect(doc);
    }

    public virtual void Finish()
    {
        @in.Finish();
    }

    public override string ToString()
    {
        string name = GetType().GetSimpleName();
        if (name.Length == 0)
        {
            // an anonymous subclass will have empty name?
            name = "FilterLeafCollector";
        }

        return name + "(" + @in + ")";
    }
}