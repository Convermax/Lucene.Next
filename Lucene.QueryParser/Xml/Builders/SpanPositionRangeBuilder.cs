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
/// Builder for <see cref="SpanPositionRangeQuery"/>
/// </summary>
public class SpanPositionRangeBuilder : SpanBuilderBase
{
    private readonly ISpanQueryBuilder factory;
    public SpanPositionRangeBuilder(ISpanQueryBuilder factory)
    {
        this.factory = factory;
    }

    public override SpanQuery GetSpanQuery(Element e)
    {
        int start = DOMUtils.GetAttribute(e, "start", 1);
        int end = DOMUtils.GetAttribute(e, "end", 1);
        Element child = DOMUtils.GetFirstChildElement(e);
        SpanQuery q = factory.GetSpanQuery(child);
        return new SpanPositionRangeQuery(q, start, end);
    }
}
