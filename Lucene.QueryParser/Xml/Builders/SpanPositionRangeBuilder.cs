using Lucene.Queries.Spans;
using Lucene.Queryparser.Xml;
using Org.W3c.Dom;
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

namespace Lucene.Queryparser.Xml.Builders;

public class SpanPositionRangeBuilder : SpanBuilderBase
{
    private readonly SpanQueryBuilder factory;
    public SpanPositionRangeBuilder(SpanQueryBuilder factory)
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
