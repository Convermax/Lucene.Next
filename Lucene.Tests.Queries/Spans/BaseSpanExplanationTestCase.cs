using static Lucene.Queries.Spans.SpanTestUtil;
using Lucene.Tests.Search;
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

namespace Lucene.Queries.Spans;
public abstract class BaseSpanExplanationTestCase : BaseExplanationTestCase
{
    /// <summary>
    /// MACRO for SpanTermQuery
    /// </summary>
    public virtual SpanQuery St(string s)
    {
        return SpanTermQuery(FIELD, s);
    }

    /// <summary>
    /// MACRO for SpanNotQuery
    /// </summary>
    public virtual SpanQuery Snot(SpanQuery i, SpanQuery e)
    {
        return SpanNotQuery(i, e);
    }

    /// <summary>
    /// MACRO for SpanOrQuery containing two SpanTerm queries
    /// </summary>
    public virtual SpanQuery Sor(string s, string e)
    {
        return SpanOrQuery(FIELD, s, e);
    }

    /// <summary>
    /// MACRO for SpanOrQuery containing two SpanQueries
    /// </summary>
    public virtual SpanQuery Sor(SpanQuery s, SpanQuery e)
    {
        return SpanOrQuery(s, e);
    }

    /// <summary>
    /// MACRO for SpanOrQuery containing three SpanTerm queries
    /// </summary>
    public virtual SpanQuery Sor(string s, string m, string e)
    {
        return SpanOrQuery(FIELD, s, m, e);
    }

    /// <summary>
    /// MACRO for SpanOrQuery containing two SpanQueries
    /// </summary>
    public virtual SpanQuery Sor(SpanQuery s, SpanQuery m, SpanQuery e)
    {
        return SpanOrQuery(s, m, e);
    }

    /// <summary>
    /// MACRO for SpanNearQuery containing two SpanTerm queries
    /// </summary>
    public virtual SpanQuery Snear(string s, string e, int slop, bool inOrder)
    {
        return Snear(St(s), St(e), slop, inOrder);
    }

    /// <summary>
    /// MACRO for SpanNearQuery containing two SpanQueries
    /// </summary>
    public virtual SpanQuery Snear(SpanQuery s, SpanQuery e, int slop, bool inOrder)
    {
        if (inOrder)
        {
            return SpanNearOrderedQuery(slop, s, e);
        }
        else
        {
            return SpanNearUnorderedQuery(slop, s, e);
        }
    }

    /// <summary>
    /// MACRO for SpanNearQuery containing three SpanTerm queries
    /// </summary>
    public virtual SpanQuery Snear(string s, string m, string e, int slop, bool inOrder)
    {
        return Snear(St(s), St(m), St(e), slop, inOrder);
    }

    /// <summary>
    /// MACRO for SpanNearQuery containing three SpanQueries
    /// </summary>
    public virtual SpanQuery Snear(SpanQuery s, SpanQuery m, SpanQuery e, int slop, bool inOrder)
    {
        if (inOrder)
        {
            return SpanNearOrderedQuery(slop, s, m, e);
        }
        else
        {
            return SpanNearUnorderedQuery(slop, s, m, e);
        }
    }

    /// <summary>
    /// MACRO for SpanFirst(SpanTermQuery)
    /// </summary>
    public virtual SpanQuery Sf(string s, int b)
    {
        return SpanFirstQuery(St(s), b);
    }
}