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
public class FilterScorable : Scorable
{
    protected readonly Scorable @in;
    /// <summary>
    /// Filter a scorer
    /// </summary>
    /// <param name = "in">the scorer to filter</param>
    public FilterScorable(Scorable @in)
    {
        this.@in = @in;
    }

    public override float Score()
    {
        return @in.Score();
    }

    public override Collection<ChildScorable> GetChildren()
    {
        return Collections.SingletonList(new ChildScorable(@in, "FILTER"));
    }
}