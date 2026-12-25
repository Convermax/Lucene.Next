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

namespace Lucene.QueryParsers.Xml;

/// <summary>
/// Factory for <see cref="IQueryBuilder"/>
/// </summary>
public class QueryBuilderFactory : IQueryBuilder
{
    internal Dictionary<string, IQueryBuilder> builders = new Dictionary();
    public virtual Query GetQuery(Element n)
    {
        IQueryBuilder builder = builders[n.GetNodeName()];
        if (builder == null)
        {
            throw new ParserException("No QueryObjectBuilder defined for node " + n.GetNodeName());
        }

        return builder.GetQuery(n);
    }

    public virtual void AddBuilder(string nodeName, IQueryBuilder builder)
    {
        builders.Put(nodeName, builder);
    }

    public virtual IQueryBuilder GetQueryBuilder(string nodeName)
    {
        return builders[nodeName];
    }
}
