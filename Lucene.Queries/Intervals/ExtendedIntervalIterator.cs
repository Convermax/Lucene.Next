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
internal class ExtendedIntervalIterator : IntervalIterator
{
    private readonly IntervalIterator @in;
    private readonly int before;
    private readonly int after;
    private bool positioned;
    /// <summary>
    /// Create a new ExtendedIntervalIterator
    /// </summary>
    /// <param name = "in">the iterator to wrap</param>
    /// <param name = "before">the number of positions to extend before the delegated interval</param>
    /// <param name = "after">the number of positions to extend beyond the delegated interval</param>
    internal ExtendedIntervalIterator(IntervalIterator @in, int before, int after)
    {
        this.@in = @in;
        this.before = before;
        this.after = after;
    }

    public override int Start()
    {
        if (positioned == false)
        {
            return -1;
        }

        int start = @in.Start();
        if (start == NO_MORE_INTERVALS)
        {
            return NO_MORE_INTERVALS;
        }

        return Math.Max(0, start - before);
    }

    public override int End()
    {
        if (positioned == false)
        {
            return -1;
        }

        int end = @in.End();
        if (end == NO_MORE_INTERVALS)
        {
            return NO_MORE_INTERVALS;
        }

        end += after;
        if (end < 0 || end == NO_MORE_INTERVALS)
        {
            // overflow
            end = NO_MORE_INTERVALS - 1;
        }

        return end;
    }

    public override int Gaps()
    {
        return @in.Gaps();
    }

    public override int NextInterval()
    {
        positioned = true;
        @in.NextInterval();
        return Start();
    }

    public override float MatchCost()
    {
        return @in.MatchCost();
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override int NextDoc()
    {
        positioned = false;
        return @in.NextDoc();
    }

    public override int Advance(int target)
    {
        positioned = false;
        return @in.Advance(target);
    }

    public override long Cost()
    {
        return @in.Cost();
    }
}