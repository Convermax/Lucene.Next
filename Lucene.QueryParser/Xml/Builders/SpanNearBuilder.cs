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
public class SpanNearBuilder : SpanBuilderBase
{
    private readonly SpanQueryBuilder factory;
    public SpanNearBuilder(SpanQueryBuilder factory)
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

        SpanQuery[] spanQueries = spans.ToArray(new SpanQuery[spans.Count]);
        return new SpanNearQuery(spanQueries, slop, inOrder);
    }
}