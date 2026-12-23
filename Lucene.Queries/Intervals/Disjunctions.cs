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
    /// <summary>
    /// The limit on gaps to pass for a parent that does not limit them
    /// </summary>
    internal const int UNLIMITED_GAPS = int.MaxValue;

    // Given a list of sources that contain disjunctions, and a combiner function,
    // pulls the disjunctions to the top of the source tree
    // eg FUNC(a, b, OR(c, "d e")) => [FUNC(a, b, c), FUNC(a, b, "d e")]
    // Alternatives of the same fixed width are combined into one disjunction, but only in a
    // combination of sources that all have a fixed width. Otherwise the alternative that is chosen
    // can change the widths of the other sources, and with them the gaps of the combined source, so
    // a match that is there when each alternative is combined separately can be missed when they are
    // combined together. A source that cannot combine alternatives even then, such as an ordered
    // source that does not limit gaps, passes false for groupFixedWidthSources.
    // If expanding the combinations that cannot be grouped would make too many sources, then they are
    // grouped anyway, rather than failing, which may miss matches
    internal static IList<IntervalsSource> PullUp(IList<IntervalsSource> sources, bool groupFixedWidthSources, Func<IList<IntervalsSource>, IntervalsSource> combiner)
    {
        IList<IList<GroupedSources>> clauses = new List<IList<GroupedSources>>();
        foreach (IntervalsSource source in sources)
        {
            // maxGaps is applied only at the top level
            clauses.Add(GroupByWidth(source.PullUpDisjunctions(UNLIMITED_GAPS)));
        }

        IList<IList<GroupedSources>> combinations = new List<IList<GroupedSources>>();
        combinations.Add(new List<GroupedSources>());
        foreach (IList<GroupedSources> alternatives in clauses)
        {
            if (alternatives.Count == 1)
            {
                combinations.ForEach(((l) => l.Add(alternatives[0])));
            }
            else
            {
                CheckSize(combinations.Count * alternatives.Count);
                IList<IList<GroupedSources>> toAdd = new List<IList<GroupedSources>>();
                foreach (GroupedSources alternative in alternatives)
                {
                    // clone the combinations so far, then append the alternative
                    foreach (IList<GroupedSources> combination in combinations)
                    {
                        IList<GroupedSources> l = new List<GroupedSources>(combination);
                        l.Add(alternative);
                        toAdd.Add(l);
                    }
                }

                combinations = toAdd;
            }
        }

        long expandedSize = 0;
        foreach (IList<GroupedSources> combination in combinations)
        {
            expandedSize += KeepsGroups(combination, groupFixedWidthSources) ? 1 : ExpandedSize(combination);
        }

        bool tooMany = expandedSize > IndexSearcher.GetMaxClauseCount();
        IList<IntervalsSource> rewritten = new List<IntervalsSource>();
        foreach (IList<GroupedSources> combination in combinations)
        {
            if (tooMany || KeepsGroups(combination, groupFixedWidthSources))
            {
                rewritten.Add(Combine(combination, combiner));
            }
            else
            {
                Expand(combination, combiner, rewritten);
            }
        }

        return rewritten;
    }

    private static bool KeepsGroups(IList<GroupedSources> combination, bool groupFixedWidthSources)
    {
        return !combination.Any(g => g.IsGroup()) || (groupFixedWidthSources && combination.All(g => g.FixedWidth()));
    }

    // The number of sources that a combination makes when its groups are expanded
    private static long ExpandedSize(IList<GroupedSources> combination)
    {
        long size = 1;
        foreach (GroupedSources group in combination)
        {
            size *= group.Sources.Count;
            if (size > int.MaxValue)
            {
                return int.MaxValue;
            }
        }

        return size;
    }

    private static IntervalsSource Combine(IList<GroupedSources> combination, Func<IList<IntervalsSource>, IntervalsSource> combiner)
    {
        return combiner.Apply(combination.Select(g => g.Combined()).ToList());
    }

    private static void Expand(IList<GroupedSources> combination, Func<IList<IntervalsSource>, IntervalsSource> combiner, IList<IntervalsSource> @out)
    {
        IList<IList<IntervalsSource>> product = new List<IList<IntervalsSource>>();
        product.Add(new List<IntervalsSource>());
        foreach (GroupedSources group in combination)
        {
            IList<IList<IntervalsSource>> next = new List<IList<IntervalsSource>>();
            foreach (IntervalsSource member in group.Sources)
            {
                foreach (IList<IntervalsSource> prefix in product)
                {
                    IList<IntervalsSource> l = new List<IntervalsSource>(prefix);
                    l.Add(member);
                    next.Add(l);
                }
            }

            product = next;
        }

        foreach (IList<IntervalsSource> sources in product)
        {
            @out.Add(combiner.Apply(sources));
        }
    }

    private static void CheckSize(int size)
    {
        if (size > IndexSearcher.GetMaxClauseCount())
        {
            throw new ArgumentException("Too many disjunctions to expand");
        }
    }

    // Sources that all have the same fixed width, so can be combined into one disjunction. A source
    // without a fixed width, or with no others of its width, is on its own
    private sealed record GroupedSources(IList<IntervalsSource> Sources)
    {
        internal bool IsGroup()
        {
            return Sources.Count > 1;
        }

        internal bool FixedWidth()
        {
            return IsFixedWidth(Sources[0]);
        }

        internal IntervalsSource Combined()
        {
            return IsGroup() ? Intervals.Or(Sources) : Sources[0];
        }
    }

    /// <summary>
    /// Pulls up the disjunctions of a wrapped source, groups them by fixed width, and re-combines each
    /// group using the function.
    /// 
    /// <p>A limit on gaps is passed on to the wrapped source, which may then group its own
    /// alternatives. Sources that need to apply the limit after all expansions should use {@link
    /// #pullUpThenLimitGaps}.
    /// </summary>
    internal static IList<IntervalsSource> PullUpThrough(IntervalsSource source, int maxGaps, Func<IntervalsSource, IntervalsSource> function)
    {
        return PullUpThrough(source.PullUpDisjunctions(maxGaps), function);
    }

    private static IList<IntervalsSource> PullUpThrough(ICollection<IntervalsSource> disjuncts, Func<IntervalsSource, IntervalsSource> function)
    {
        IList<IntervalsSource> pulledUp = new List<IntervalsSource>();
        foreach (GroupedSources group in GroupByWidth(disjuncts))
        {
            pulledUp.Add(function.Apply(group.Combined()));
        }

        return pulledUp;
    }

    /// <summary>
    /// Like {@link #pullUpThrough}, but a limit on gaps is applied after wrapped sources are expanded.
    /// 
    /// <p>The wrapped source is pulled up with no limit, so it expands its disjunctions in full and
    /// nothing under it is grouped, and the limit is then applied to each of the expanded
    /// alternatives. Used by sources that look at the extent of the intervals they wrap, such as
    /// {@code containing} or the not-sources: if the wrapped source grouped its alternatives, a
    /// narrower interval could hide a wider one that the source would have accepted.
    /// </summary>
    internal static IList<IntervalsSource> PullUpThenLimitGaps(IntervalsSource source, int maxGaps, Func<IntervalsSource, IntervalsSource> function)
    {
        if (maxGaps != UNLIMITED_GAPS)
        {
            return PullUpThrough(LimitGaps(source.PullUpDisjunctions(UNLIMITED_GAPS), maxGaps), function);
        }

        return PullUpThrough(source, maxGaps, function);
    }

    /// <summary>
    /// Applies a limit on gaps to sources whose disjunctions have already been expanded. Pulling up
    /// such a source cannot expand anything further, it only returns it with the limit applied
    /// </summary>
    internal static IList<IntervalsSource> LimitGaps(ICollection<IntervalsSource> expanded, int maxGaps)
    {
        IList<IntervalsSource> limited = new List<IntervalsSource>();
        foreach (IntervalsSource source in expanded)
        {
            limited.AddAll(source.PullUpDisjunctions(maxGaps));
        }

        return limited;
    }

    private static bool IsFixedWidth(IntervalsSource source)
    {
        return source.MinExtent() == source.MaxExtent();
    }

    // Group clauses that always match intervals of the same fixed width by that width.
    // Variable-width clauses each form their own GroupedSources.
    private static IList<GroupedSources> GroupByWidth(ICollection<IntervalsSource> disjuncts)
    {
        IList<GroupedSources> grouped = new List<GroupedSources>();
        IDictionary<int, IList<IntervalsSource>> fixedByWidth = new LinkedHashMap<int, IList<IntervalsSource>>();
        IList<IntervalsSource> variableWidth = new List<IntervalsSource>();
        foreach (IntervalsSource disj in disjuncts)
        {
            if (IsFixedWidth(disj))
            {
                fixedByWidth.ComputeIfAbsent(disj.MinExtent(), (_) => new List<IntervalsSource>()).Add(disj);
            }
            else
            {
                variableWidth.Add(disj);
            }
        }

        foreach (IList<IntervalsSource> sources in fixedByWidth.Values)
        {
            grouped.Add(new GroupedSources(sources));
        }

        foreach (IntervalsSource disj in variableWidth)
        {
            grouped.Add(new GroupedSources(new List<IntervalsSource> { disj }));
        }

        return grouped;
    }
}