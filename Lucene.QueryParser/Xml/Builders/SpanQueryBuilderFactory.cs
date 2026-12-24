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

public class SpanQueryBuilderFactory : SpanQueryBuilder
{
    private readonly Dictionary<string, SpanQueryBuilder> builders = new Dictionary();
    public virtual Query GetQuery(Element e)
    {
        return GetSpanQuery(e);
    }

    public virtual void AddBuilder(string nodeName, SpanQueryBuilder builder)
    {
        builders.Put(nodeName, builder);
    }

    public virtual SpanQuery GetSpanQuery(Element e)
    {
        SpanQueryBuilder builder = builders[e.GetNodeName()];
        if (builder == null)
        {
            throw new ParserException("No SpanQueryObjectBuilder defined for node " + e.GetNodeName());
        }

        return builder.GetSpanQuery(e);
    }
}
