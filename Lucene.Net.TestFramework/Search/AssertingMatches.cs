using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Tests.Search;
public class AssertingMatches : Matches
{
    private readonly Matches @in;
    public AssertingMatches(Matches matches)
    {
        this.@in = matches;
    }

    public virtual MatchesIterator GetMatches(string field)
    {
        MatchesIterator mi = @in.GetMatches(field);
        if (mi == null)
            return null;
        return new AssertingMatchesIterator(mi);
    }

    public virtual Collection<Matches> GetSubMatches()
    {
        return Collections.Singleton(@in);
    }

    public virtual IEnumerator<string> GetEnumerator()
    {
        return @in.GetEnumerator();
    }

    public static Matches UnWrap(Matches m)
    {
        while (m is AssertingMatches)
        {
            m = (((AssertingMatches)(m)).@in);
        }

        return m;
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
    {
        return GetEnumerator();
    }
}