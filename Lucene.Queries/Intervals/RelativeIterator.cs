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
internal abstract class RelativeIterator : IntervalIterator
{
    internal readonly IntervalIterator a;
    internal readonly IntervalIterator b;
    internal bool bpos;
    internal RelativeIterator(IntervalIterator a, IntervalIterator b)
    {
        this.a = a;
        this.b = b;
    }

    public override int DocID()
    {
        return a.DocID();
    }

    public override int NextDoc()
    {
        int doc = a.NextDoc();
        Reset();
        return doc;
    }

    public override int Advance(int target)
    {
        int doc = a.Advance(target);
        Reset();
        return doc;
    }

    public override long Cost()
    {
        return a.Cost();
    }

    protected virtual void Reset()
    {
        int doc = a.DocID();
        bpos = b.DocID() == doc || (b.DocID() < doc && b.Advance(doc) == doc);
    }

    public override int Start()
    {
        return a.Start();
    }

    public override int End()
    {
        return a.End();
    }

    public override int Gaps()
    {
        return a.Gaps();
    }

    public override float MatchCost()
    {
        return a.MatchCost() + b.MatchCost();
    }
}