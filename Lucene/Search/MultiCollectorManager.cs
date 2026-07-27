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
public class MultiCollectorManager : CollectorManager<Collector, object[]>
{
    private readonly CollectorManager<Collector, object>[] collectorManagers;
    public MultiCollectorManager(params CollectorManager<Collector, object>[] collectorManagers)
    {
        if (collectorManagers.Length < 1)
        {
            throw new ArgumentException("There must be at least one collector manager");
        }

        foreach (CollectorManager<Collector, object> collectorManager in collectorManagers)
        {
            if (collectorManager == null)
            {
                throw new ArgumentException("Collector managers should all be non-null");
            }
        }

        this.collectorManagers = (CollectorManager<Collector, object>[])(collectorManagers);
    }

    public virtual Collector NewCollector()
    {
        Collector[] collectors = new Collector[collectorManagers.Length];
        for (int i = 0; i < collectorManagers.Length; i++)
        {
            collectors[i] = collectorManagers[i].NewCollector();
        }

        return MultiCollector.Wrap(collectors);
    }

    public object[] Reduce(ICollection<Collector> reducibleCollectors)
    {
        int size = reducibleCollectors.Count;
        object[] results = new object[collectorManagers.Length];
        for (int i = 0; i < collectorManagers.Length; i++)
        {
            IList<Collector> reducibleCollector = new List<Collector>(size);
            foreach (Collector collector in reducibleCollectors)
            {
                // MultiCollector will not actually wrap the collector if only one is provided, so we
                // check the instance type here:
                if (collector is MultiCollector mc)
                {
                    reducibleCollector.Add(mc.GetCollectors()[i]);
                }
                else
                {
                    reducibleCollector.Add(collector);
                }
            }

            results[i] = collectorManagers[i].Reduce(reducibleCollector);
        }

        return results;
    }
}