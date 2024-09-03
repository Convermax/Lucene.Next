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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public class TotalHitCountCollectorManager : CollectorManager<TotalHitCountCollector, int>
{
    public virtual TotalHitCountCollector NewCollector()
    {
        return new TotalHitCountCollector();
    }

    public virtual int Reduce(Collection<TotalHitCountCollector> collectors)
    {
        int totalHits = 0;
        foreach (TotalHitCountCollector collector in collectors)
        {
            totalHits += collector.GetTotalHits();
        }

        return totalHits;
    }
}