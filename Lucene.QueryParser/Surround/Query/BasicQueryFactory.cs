using Lucene.Index;
using Lucene.Queries.Spans;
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

namespace Lucene.Queryparser.Surround.Query;
public class BasicQueryFactory
{
    public BasicQueryFactory(int maxBasicQueries)
    {
        this.maxBasicQueries = maxBasicQueries;
        this.queriesMade = 0;
    }

    public BasicQueryFactory() : this(1024)
    {
    }

    private int maxBasicQueries;
    private int queriesMade;
    public virtual int GetNrQueriesMade()
    {
        return queriesMade;
    }

    public virtual int GetMaxBasicQueries()
    {
        return maxBasicQueries;
    }

    public override string ToString()
    {
        return GetType().GetName() + "(maxBasicQueries: " + maxBasicQueries + ", queriesMade: " + queriesMade + ")";
    }

    private bool AtMax()
    {
        return queriesMade >= maxBasicQueries;
    }

    protected virtual void CheckMax()
    {
        lock (this)
        {
            if (AtMax())
                throw new TooManyBasicQueries(GetMaxBasicQueries());
            queriesMade++;
        }
    }

    public virtual TermQuery NewTermQuery(Term term)
    {
        CheckMax();
        return new TermQuery(term);
    }

    public virtual SpanTermQuery NewSpanTermQuery(Term term)
    {
        CheckMax();
        return new SpanTermQuery(term);
    }

    public override int GetHashCode()
    {
        return GetType().GetHashCode() ^ (AtMax() ? 7 : 31 * 32);
    }

    /// <summary>
    /// Two BasicQueryFactory's are equal when they generate the same types of basic queries, or both
    /// cannot generate queries anymore.
    /// </summary>
    public override bool Equals(object obj)
    {
        if (!(obj is BasicQueryFactory))
            return false;
        BasicQueryFactory other = (BasicQueryFactory)(obj);
        return AtMax() == other.AtMax();
    }
}