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
        if (name.Length() == 0)
        {
            // an anonoymous subclass will have empty name?
            name = "FilterLeafCollector";
        }

        return name + "(" + @in + ")";
    }
}