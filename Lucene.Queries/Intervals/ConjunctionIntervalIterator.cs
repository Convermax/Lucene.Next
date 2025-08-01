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
internal abstract class ConjunctionIntervalIterator : IntervalIterator
{
    internal readonly DocIdSetIterator approximation;
    internal readonly IReadOnlyList<IntervalIterator> subIterators;
    internal readonly float cost;
    internal ConjunctionIntervalIterator(IReadOnlyList<IntervalIterator> subIterators)
    {
        this.approximation = ConjunctionUtils.IntersectIterators(subIterators);
        this.subIterators = subIterators;
        float costsum = 0;
        foreach (IntervalIterator it in subIterators)
        {
            costsum += it.MatchCost();
        }

        this.cost = costsum;
    }

    public override int DocID()
    {
        return approximation.DocID();
    }

    public override int NextDoc()
    {
        int doc = approximation.NextDoc();
        if (doc != NO_MORE_DOCS)
        {
            Reset();
        }

        return doc;
    }

    public override int Advance(int target)
    {
        int doc = approximation.Advance(target);
        if (doc != NO_MORE_DOCS)
        {
            Reset();
        }

        return doc;
    }

    protected abstract void Reset();
    public override long Cost()
    {
        return approximation.Cost();
    }

    public override float MatchCost()
    {
        return cost;
    }
}