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
public sealed class AssertingQuery : Query
{
    private readonly Random random;
    private readonly Query @in;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public AssertingQuery(Random random, Query @in)
    {
        this.random = random;
        this.@in = @in;
    }

    /// <summary>
    /// Wrap a query if necessary.
    /// </summary>
    public static Query Wrap(Random random, Query query)
    {
        return query is AssertingQuery ? query : new AssertingQuery(random, query);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        if (Asserts.Enabled && !(boost >= 0))
            throw new InvalidOperationException("boost>=0");
        return new AssertingWeight(new Random(random.NextInt()), @in.CreateWeight(searcher, scoreMode, boost), scoreMode);
    }

    public override string ToString(string field)
    {
        return @in.ToString(field);
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && @in.Equals(((AssertingQuery)(other)).@in);
    }

    public override int GetHashCode()
    {
        return -@in.GetHashCode();
    }

    public Random GetRandom()
    {
        return random;
    }

    public Query GetIn()
    {
        return @in;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query rewritten = @in.Rewrite(indexSearcher);
        if (rewritten == @in)
        {
            return base.Rewrite(indexSearcher);
        }
        else
        {
            return Wrap(new Random(random.NextInt()), rewritten);
        }
    }

    public override void Visit(QueryVisitor visitor)
    {
        @in.Visit(visitor);
    }
}