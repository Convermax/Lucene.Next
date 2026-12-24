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

public class BooleanQueryBuilder : QueryBuilder
{
    private readonly QueryBuilder factory;
    public BooleanQueryBuilder(QueryBuilder factory)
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
                BooleanClause.Occur occurs = GetOccursValue(clauseElem);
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

    internal static BooleanClause.Occur GetOccursValue(Element clauseElem)
    {
        string occs = clauseElem.GetAttribute("occurs");
        if (occs == null || "should".EqualsIgnoreCase(occs))
        {
            return BooleanClause.Occur.SHOULD;
        }
        else if ("must".EqualsIgnoreCase(occs))
        {
            return BooleanClause.Occur.MUST;
        }
        else if ("mustNot".EqualsIgnoreCase(occs))
        {
            return BooleanClause.Occur.MUST_NOT;
        }
        else if ("filter".Equals(occs))
        {
            return BooleanClause.Occur.FILTER;
        }

        throw new ParserException("Invalid value for \"occurs\" attribute of clause:" + occs);
    }
}
