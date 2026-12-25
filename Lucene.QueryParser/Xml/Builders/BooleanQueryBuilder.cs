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
/// Builder for <see cref="BooleanQuery"/>
/// </summary>
public class BooleanQueryBuilder : IQueryBuilder
{
    private readonly IQueryBuilder factory;
    public BooleanQueryBuilder(IQueryBuilder factory)
    {
        this.factory = factory;
    }

    public virtual Query GetQuery(Element e)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.SetMinimumNumberShouldMatch(DOMUtils.GetAttribute(e, "minimumNumberShouldMatch", 0));
        NodeList nl = e.GetChildNodes();
        int nlLen = nl.GetLength();
        for (int i = 0; i < nlLen; i++)
        {
            Node node = nl.Item(i);
            if (node.GetNodeName().Equals("Clause"))
            {
                Element clauseElem = (Element)(node);
                Occur occurs = GetOccursValue(clauseElem);
                Element clauseQuery = DOMUtils.GetFirstChildOrFail(clauseElem);
                Query q = factory.GetQuery(clauseQuery);
                bq.Add(new BooleanClause(q, occurs));
            }
        }

        Query q = bq.Build();
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        if (boost != 1F)
        {
            q = new BoostQuery(q, boost);
        }

        return q;
    }

    internal static Occur GetOccursValue(Element clauseElem)
    {
        string occs = clauseElem.GetAttribute("occurs");
        if (occs == null || "should".EqualsIgnoreCase(occs))
        {
            return Occur.SHOULD;
        }
        else if ("must".EqualsIgnoreCase(occs))
        {
            return Occur.MUST;
        }
        else if ("mustNot".EqualsIgnoreCase(occs))
        {
            return Occur.MUST_NOT;
        }
        else if ("filter".Equals(occs))
        {
            return Occur.FILTER;
        }

        throw new ParserException("Invalid value for \"occurs\" attribute of clause:" + occs);
    }
}
