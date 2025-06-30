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

namespace Lucene.Queries.Spans;
internal class SpanDisjunctionDISIApproximation : DocIdSetIterator
{
    internal readonly SpanDisiPriorityQueue subIterators;
    internal readonly long cost;
    public SpanDisjunctionDISIApproximation(SpanDisiPriorityQueue subIterators)
    {
        this.subIterators = subIterators;
        long cost = 0;
        foreach (SpanDisiWrapper w in subIterators)
        {
            cost += w.cost;
        }

        this.cost = cost;
    }

    public override long Cost()
    {
        return cost;
    }

    public override int DocID()
    {
        return subIterators.Top().doc;
    }

    public override int NextDoc()
    {
        SpanDisiWrapper top = subIterators.Top();
        int doc = top.doc;
        do
        {
            top.doc = top.approximation.NextDoc();
            top = subIterators.UpdateTop();
        }
        while (top.doc == doc);
        return top.doc;
    }

    public override int Advance(int target)
    {
        SpanDisiWrapper top = subIterators.Top();
        do
        {
            top.doc = top.approximation.Advance(target);
            top = subIterators.UpdateTop();
        }
        while (top.doc < target);
        return top.doc;
    }
}