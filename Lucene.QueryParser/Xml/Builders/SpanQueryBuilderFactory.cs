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
/// Factory for <see cref="ISpanQueryBuilder"/>s
/// </summary>
public class SpanQueryBuilderFactory : ISpanQueryBuilder
{
    private readonly Dictionary<string, ISpanQueryBuilder> builders = new Dictionary();
    public virtual Query GetQuery(Element e)
    {
        return GetSpanQuery(e);
    }

    public virtual void AddBuilder(string nodeName, ISpanQueryBuilder builder)
    {
        builders.Put(nodeName, builder);
    }

    public virtual SpanQuery GetSpanQuery(Element e)
    {
        ISpanQueryBuilder builder = builders[e.GetNodeName()];
        if (builder == null)
        {
            throw new ParserException("No SpanQueryObjectBuilder defined for node " + e.GetNodeName());
        }

        return builder.GetSpanQuery(e);
    }
}
