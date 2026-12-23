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

namespace Lucene.Tests.Search;
internal class AssertingMatchesIterator : MatchesIterator
{
    private readonly MatchesIterator @in;
    private State state = State.UNPOSITIONED;
    private enum State
    {
        UNPOSITIONED,
        ITERATING,
        EXHAUSTED
    }

    internal AssertingMatchesIterator(MatchesIterator @in)
    {
        this.@in = @in;
    }

    public virtual bool Next()
    {
        if (Asserts.Enabled && !(state != State.EXHAUSTED))
            throw new InvalidOperationException(Convert.ToString(state));
        bool more = @in.Next();
        if (more == false)
        {
            state = State.EXHAUSTED;
        }
        else
        {
            state = State.ITERATING;
        }

        return more;
    }

    public virtual int StartPosition()
    {
        if (Asserts.Enabled && !(state == State.ITERATING))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.StartPosition();
    }

    public virtual int EndPosition()
    {
        if (Asserts.Enabled && !(state == State.ITERATING))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.EndPosition();
    }

    public virtual int StartOffset()
    {
        if (Asserts.Enabled && !(state == State.ITERATING))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.StartOffset();
    }

    public virtual int EndOffset()
    {
        if (Asserts.Enabled && !(state == State.ITERATING))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.EndOffset();
    }

    public virtual MatchesIterator GetSubMatches()
    {
        if (Asserts.Enabled && !(state == State.ITERATING))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.GetSubMatches();
    }

    public virtual Query GetQuery()
    {
        if (Asserts.Enabled && !(state == State.ITERATING))
            throw new InvalidOperationException(Convert.ToString(state));
        return @in.GetQuery();
    }
}