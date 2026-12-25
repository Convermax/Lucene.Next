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
/// Builder for <see cref="SpanNotQuery"/>
/// </summary>
public class SpanNotBuilder : SpanBuilderBase
{
    private readonly ISpanQueryBuilder factory;
    public SpanNotBuilder(ISpanQueryBuilder factory)
    {
        this.factory = factory;
    }

    public override SpanQuery GetSpanQuery(Element e)
    {
        Element includeElem = DOMUtils.GetChildByTagOrFail(e, "Include");
        includeElem = DOMUtils.GetFirstChildOrFail(includeElem);
        Element excludeElem = DOMUtils.GetChildByTagOrFail(e, "Exclude");
        excludeElem = DOMUtils.GetFirstChildOrFail(excludeElem);
        SpanQuery include = factory.GetSpanQuery(includeElem);
        SpanQuery exclude = factory.GetSpanQuery(excludeElem);
        return new SpanNotQuery(include, exclude);
    }
}
