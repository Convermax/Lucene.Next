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

public class ConstantScoreQueryBuilder : QueryBuilder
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
