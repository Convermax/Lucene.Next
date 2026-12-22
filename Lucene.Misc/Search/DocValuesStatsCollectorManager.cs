using Lucene.Search;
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

namespace Lucene.Misc.Search;
public class DocValuesStatsCollectorManager<T, S> : CollectorManager<DocValuesStatsCollector, S>
    where S : DocValuesStats<T>
{
    private readonly Func<S> statsSupplier;
    /// <summary>
    /// Creates a new DocValuesStatsCollectorManager.
    /// </summary>
    /// <param name = "statsSupplier">a supplier that creates new stats instances for each collector</param>
    public DocValuesStatsCollectorManager(Func<S> statsSupplier)
    {
        this.statsSupplier = statsSupplier;
    }

    public virtual DocValuesStatsCollector NewCollector()
    {
        return new DocValuesStatsCollector(statsSupplier.Get());
    }

    public virtual S Reduce(ICollection<DocValuesStatsCollector> collectors)
    {
        S merged = statsSupplier.Get();
        foreach (DocValuesStatsCollector collector in collectors)
        {
            S stats = (S)(collector.GetStats());
            merged.Merge(stats);
        }

        return merged;
    }
}