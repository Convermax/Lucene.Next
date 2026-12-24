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

public class SpanNotBuilder : SpanBuilderBase
{
    private readonly SpanQueryBuilder factory;
    public SpanNotBuilder(SpanQueryBuilder factory)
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
