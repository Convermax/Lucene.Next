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

namespace Lucene.Queries.Intervals;
internal sealed class Disjunctions
{
    public static IList<IntervalsSource> PullUp(IList<IntervalsSource> sources, Func<IList<IntervalsSource>, IntervalsSource> function)
    {
        IList<IList<IntervalsSource>> rewritten = new List<IList<IntervalsSource>>();
        rewritten.Add(new List<IntervalsSource>());
        foreach (IntervalsSource source in sources)
        {
            IList<IntervalsSource> disjuncts = SplitDisjunctions(source);
            if (disjuncts.Count == 1)
            {
                rewritten.ForEach(((l) => l.Add(disjuncts[0])));
            }
            else
            {
                if (rewritten.Count * disjuncts.Count > IndexSearcher.GetMaxClauseCount())
                {
                    throw new ArgumentException("Too many disjunctions to expand");
                }

                IList<IList<IntervalsSource>> toAdd = new List<IList<IntervalsSource>>();
                foreach (IntervalsSource disj in disjuncts)
                {
                    // clone the rewritten list, then append the disjunct
                    foreach (IList<IntervalsSource> subList in rewritten)
                    {
                        IList<IntervalsSource> l = new List<IntervalsSource>(subList);
                        l.Add(disj);
                        toAdd.Add(l);
                    }
                }

                rewritten = toAdd;
            }
        }

        if (rewritten.Count == 1)
        {
            return Collections.SingletonList(function.Apply(rewritten[0]));
        }

        return rewritten.Stream().Map(function).ToList();
    }

    // Given a source containing disjunctions, and a mapping function,
    // pulls the disjunctions to the top of the source tree
    public static IList<IntervalsSource> PullUp(IntervalsSource source, Func<IntervalsSource, IntervalsSource> function)
    {
        IList<IntervalsSource> disjuncts = SplitDisjunctions(source);
        if (disjuncts.Count == 1)
        {
            return Collections.SingletonList(function.Apply(disjuncts[0]));
        }

        return disjuncts.Stream().Map(function).ToList();
    }

    // Separate out disjunctions into individual sources
    // Clauses that have a minExtent of 1 are grouped together and treated as a single
    // source, as any overlapping intervals of length 1 can be treated as identical,
    // and we know that all combinatorial sources have a minExtent > 1
    private static IList<IntervalsSource> SplitDisjunctions(IntervalsSource source)
    {
        IList<IntervalsSource> singletons = new List<IntervalsSource>();
        IList<IntervalsSource> nonSingletons = new List<IntervalsSource>();
        foreach (IntervalsSource disj in source.PullUpDisjunctions())
        {
            if (disj.MinExtent() == 1)
            {
                singletons.Add(disj);
            }
            else
            {
                nonSingletons.Add(disj);
            }
        }

        IList<IntervalsSource> split = new List<IntervalsSource>();
        if (singletons.Count > 0)
        {
            split.Add(Intervals.Or(singletons.ToArray<IntervalsSource[]>()));
        }

        split.AddAll(nonSingletons);
        return split;
    }
}