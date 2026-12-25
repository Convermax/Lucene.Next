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
/// Builder for <see cref="ConstantScoreQuery"/>
/// </summary>
public class ConstantScoreQueryBuilder : IQueryBuilder
{
    private readonly QueryBuilderFactory queryFactory;
    public ConstantScoreQueryBuilder(QueryBuilderFactory queryFactory)
    {
        this.queryFactory = queryFactory;
    }

    public virtual Query GetQuery(Element e)
    {
        Element queryElem = DOMUtils.GetFirstChildOrFail(e);
        Query q = new ConstantScoreQuery(queryFactory.GetQuery(queryElem));
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        if (boost != 1F)
        {
            q = new BoostQuery(q, boost);
        }

        return q;
    }
}
