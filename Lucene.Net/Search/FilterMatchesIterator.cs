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

namespace Org.Apache.Lucene.Search;
public abstract class FilterMatchesIterator : MatchesIterator
{
    /// <summary>
    /// The delegate
    /// </summary>
    protected readonly MatchesIterator @in;
    /// <summary>
    /// Create a new FilterMatchesIterator
    /// </summary>
    /// <param name = "in">the delegate</param>
    protected FilterMatchesIterator(MatchesIterator @in)
    {
        this.@in = @in;
    }

    public virtual bool Next()
    {
        return @in.Next();
    }

    public virtual int StartPosition()
    {
        return @in.StartPosition();
    }

    public virtual int EndPosition()
    {
        return @in.EndPosition();
    }

    public virtual int StartOffset()
    {
        return @in.StartOffset();
    }

    public virtual int EndOffset()
    {
        return @in.EndOffset();
    }

    public virtual MatchesIterator GetSubMatches()
    {
        return @in.GetSubMatches();
    }

    public virtual Query GetQuery()
    {
        return @in.GetQuery();
    }
}