using Lucene.Queries.Spans;
using Lucene.QueryParsers.Xml;
using Lucene.Search;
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
/// Base class for building <see cref="SpanQuery"/>s
/// </summary>
public abstract class SpanBuilderBase : ISpanQueryBuilder
{
    public virtual Query GetQuery(Element e)
    {
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        SpanQuery q = GetSpanQuery(e);
        if (boost == 1.0F)
        {
            return q;
        }

        return new BoostQuery(q, boost);
    }

    public abstract Lucene.Queries.Spans.SpanQuery GetSpanQuery(Element e);
}
