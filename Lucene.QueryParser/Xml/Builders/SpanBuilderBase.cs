using Lucene.Queries.Spans;
using Lucene.Queryparser.Xml;
using Lucene.Search;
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

public abstract class SpanBuilderBase : SpanQueryBuilder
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
