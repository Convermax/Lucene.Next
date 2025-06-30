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

namespace Lucene.Misc.Search;
public sealed class HumanReadableQuery : Query
{
    private readonly Query @in;
    private readonly string description;
    /// <summary>
    /// Create a new HumanReadableQuery
    /// </summary>
    /// <param name = "in">the query to wrap</param>
    /// <param name = "description">a human-readable description, used in toString()</param>
    public HumanReadableQuery(Query @in, string description)
    {
        this.@in = @in;
        this.description = description;
    }

    /// <summary>
    /// </summary>
    /// <returns>the wrapped Query</returns>
    public Query GetWrappedQuery()
    {
        return @in;
    }

    /// <summary>
    /// </summary>
    /// <returns>the query description</returns>
    public string GetDescription()
    {
        return description;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        return @in;
    }

    public override string ToString(string field)
    {
        return this.GetDescription() + ":" + @in.ToString(field);
    }

    public override void Visit(QueryVisitor visitor)
    {
        @in.Visit(visitor);
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && @in.Equals(((HumanReadableQuery)(other)).@in);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        throw new NotSupportedException("HumanReadableQuery does not support #createWeight()");
    }

    public override int GetHashCode()
    {
        return 31 * ClassHash() + @in.GetHashCode();
    }
}