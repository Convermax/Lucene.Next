using Lucene.Tests.Search;
using static Lucene.Queries.Spans.SpanTestUtil;

namespace Lucene.Queries.Spans;

public abstract class BaseSpanExplanationTestCase : BaseExplanationTestCase
{
    /// <summary>
    /// MACRO for SpanTermQuery
    /// </summary>
    public virtual SpanQuery St(string s)
    {
        return SpanTermQuery(FieldName, s);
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
        return SpanOrQuery(FieldName, s, e);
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
        return SpanOrQuery(FieldName, s, m, e);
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
