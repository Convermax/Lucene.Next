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
/// Builder for <see cref="DisjunctionMaxQuery"/>
/// </summary>
public class DisjunctionMaxQueryBuilder : IQueryBuilder
{
    private readonly IQueryBuilder factory;
    public DisjunctionMaxQueryBuilder(IQueryBuilder factory)
    {
        this.factory = factory;
    }

    public virtual Query GetQuery(Element e)
    {
        float tieBreaker = DOMUtils.GetAttribute(e, "tieBreaker", 0.0F);
        IList<Query> disjuncts = new List();
        NodeList nl = e.GetChildNodes();
        int nlLen = nl.GetLength();
        for (int i = 0; i < nlLen; i++)
        {
            Node node = nl.Item(i);
            if (node is Element queryElem)
            {
                // all elements are disjuncts.
                Query q = factory.GetQuery(queryElem);
                disjuncts.Add(q);
            }
        }

        Query q = new DisjunctionMaxQuery(disjuncts, tieBreaker);
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        if (boost != 1F)
        {
            q = new BoostQuery(q, boost);
        }

        return q;
    }
}
