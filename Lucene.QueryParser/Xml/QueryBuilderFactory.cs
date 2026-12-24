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

namespace Lucene.Queryparser.Xml;

public class QueryBuilderFactory : QueryBuilder
{
    internal Dictionary<string, QueryBuilder> builders = new Dictionary();
    public virtual Query GetQuery(Element n)
    {
        QueryBuilder builder = builders[n.GetNodeName()];
        if (builder == null)
        {
            throw new ParserException("No QueryObjectBuilder defined for node " + n.GetNodeName());
        }

        return builder.GetQuery(n);
    }

    public virtual void AddBuilder(string nodeName, QueryBuilder builder)
    {
        builders.Put(nodeName, builder);
    }

    public virtual QueryBuilder GetQueryBuilder(string nodeName)
    {
        return builders[nodeName];
    }
}
