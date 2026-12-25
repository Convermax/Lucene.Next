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
/// Builder for <see cref="SpanNearQuery"/>
/// </summary>
public class SpanNearBuilder : SpanBuilderBase
{
    private readonly ISpanQueryBuilder factory;
    public SpanNearBuilder(ISpanQueryBuilder factory)
    {
        this.factory = factory;
    }

    public override SpanQuery GetSpanQuery(Element e)
    {
        string slopString = DOMUtils.GetAttributeOrFail(e, "slop");
        int slop = int.Parse(slopString);
        bool inOrder = DOMUtils.GetAttribute(e, "inOrder", false);
        IList<SpanQuery> spans = new List();
        for (Node kid = e.GetFirstChild(); kid != null; kid = kid.GetNextSibling())
        {
            if (kid.GetNodeType() == Node.ELEMENT_NODE)
            {
                spans.Add(factory.GetSpanQuery((Element)(kid)));
            }
        }

        SpanQuery[] spanQueries = spans.ToArray<SpanQuery[]>();
        return new SpanNearQuery(spanQueries, slop, inOrder);
    }
}
