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
public abstract class IntervalFilter : IntervalIterator
{
    protected readonly IntervalIterator @in;
    /// <summary>
    /// Create a new filter
    /// </summary>
    public IntervalFilter(IntervalIterator @in)
    {
        this.@in = Objects.RequireNonNull(@in);
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override int NextDoc()
    {
        return @in.NextDoc();
    }

    public override int Advance(int target)
    {
        return @in.Advance(target);
    }

    public override long Cost()
    {
        return @in.Cost();
    }

    public override int Start()
    {
        return @in.Start();
    }

    public override int End()
    {
        return @in.End();
    }

    public override int Gaps()
    {
        return @in.Gaps();
    }

    public override float MatchCost()
    {
        return @in.MatchCost();
    }

    /// <summary>
    /// </summary>
    /// <returns>{@code true} if the wrapped iterator's interval should be passed on</returns>
    protected abstract bool Accept();
    public override int NextInterval()
    {
        int next;
        do
        {
            next = @in.NextInterval();
        }
        while (next != IntervalIterator.NO_MORE_INTERVALS && Accept() == false);
        return next;
    }
}