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
internal abstract class FilteringIntervalIterator : ConjunctionIntervalIterator
{
    internal readonly IntervalIterator a;
    internal readonly IntervalIterator b;
    internal bool bpos;
    protected FilteringIntervalIterator(IntervalIterator a, IntervalIterator b) : base(DummyArrays.AsList(a, b))
    {
        this.a = a;
        this.b = b;
    }

    public override int Start()
    {
        if (bpos == false)
        {
            return NO_MORE_INTERVALS;
        }

        return a.Start();
    }

    public override int End()
    {
        if (bpos == false)
        {
            return NO_MORE_INTERVALS;
        }

        return a.End();
    }

    public override int Gaps()
    {
        return a.Gaps();
    }

    protected override void Reset()
    {
        bpos = b.NextInterval() != NO_MORE_INTERVALS;
    }
}