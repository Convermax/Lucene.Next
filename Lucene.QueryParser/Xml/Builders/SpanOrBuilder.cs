using Lucene.Queries.Spans;
using Lucene.QueryParsers.Xml;
using Org.W3c.Dom;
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

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="SpanOrQuery"/>
/// </summary>
public class SpanOrBuilder : SpanBuilderBase
{
    private readonly ISpanQueryBuilder factory;
    public SpanOrBuilder(ISpanQueryBuilder factory)
    {
        this.factory = factory;
    }

    public override SpanQuery GetSpanQuery(Element e)
    {
        IList<SpanQuery> clausesList = new List();
        for (Node kid = e.GetFirstChild(); kid != null; kid = kid.GetNextSibling())
        {
            if (kid.GetNodeType() == Node.ELEMENT_NODE)
            {
                SpanQuery clause = factory.GetSpanQuery((Element)(kid));
                clausesList.Add(clause);
            }
        }

        SpanQuery[] clauses = clausesList.ToArray<SpanQuery[]>();
        return new SpanOrQuery(clauses);
    }
}
