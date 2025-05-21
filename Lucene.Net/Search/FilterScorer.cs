using Org.Apache.Lucene.Util;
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
public abstract class FilterScorer : Scorer, Unwrappable<Scorer>
{
    protected readonly Scorer @in;
    /// <summary>
    /// Create a new FilterScorer with a specific weight
    /// </summary>
    /// <param name = "in">the {@link Scorer} to wrap</param>
    public FilterScorer(Scorer @in)
    {
        if (@in == null)
        {
            throw new NullReferenceException("wrapped Scorer must not be null");
        }

        this.@in = @in;
    }

    public override float Score()
    {
        return @in.Score();
    }

    public override int DocID()
    {
        return @in.DocID();
    }

    public override DocIdSetIterator GetEnumerator()
    {
        return @in.GetEnumerator();
    }

    public override TwoPhaseIterator TwoPhaseIterator()
    {
        return @in.TwoPhaseIterator();
    }

    public virtual Scorer Unwrap()
    {
        return @in;
    }
}