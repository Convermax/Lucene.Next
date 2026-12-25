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
/// Builder for <see cref="SpanFirstQuery"/>
/// </summary>
public class SpanFirstBuilder : SpanBuilderBase
{
    private readonly ISpanQueryBuilder factory;
    public SpanFirstBuilder(ISpanQueryBuilder factory)
    {
        this.factory = factory;
    }

    public override SpanQuery GetSpanQuery(Element e)
    {
        int end = DOMUtils.GetAttribute(e, "end", 1);
        Element child = DOMUtils.GetFirstChildElement(e);
        SpanQuery q = factory.GetSpanQuery(child);
        return new SpanFirstQuery(q, end);
    }
}
