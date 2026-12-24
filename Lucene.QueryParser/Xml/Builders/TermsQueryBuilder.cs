using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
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
/// Builds a BooleanQuery from all of the terms found in the XML element using the choice of analyzer
/// </summary>
public class TermsQueryBuilder : QueryBuilder
{
    private readonly Analyzer analyzer;
    public TermsQueryBuilder(Analyzer analyzer)
    {
        this.analyzer = analyzer;
    }

    public virtual Query GetQuery(Element e)
    {
        string fieldName = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string text = DOMUtils.GetNonBlankTextOrFail(e);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.SetMinimumNumberShouldMatch(DOMUtils.GetAttribute(e, "minimumNumberShouldMatch", 0));
        try
        {
            using (TokenStream ts = analyzer.TokenStream(fieldName, text))
            {
                TermToBytesRefAttribute termAtt = ts.AddAttribute(typeof(TermToBytesRefAttribute));
                Term term = null;
                ts.Reset();
                while (ts.IncrementToken())
                {
                    term = new Term(fieldName, termAtt.GetBytesRef());
                    bq.Add(new BooleanClause(new TermQuery(term), BooleanClause.Occur.SHOULD));
                }

                ts.End();
            }
        }
        catch (System.IO.IOException ioe)
        {
            throw new Exception("Error constructing terms from index:" + ioe);
        }

        Query q = bq.Build();
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        return new BoostQuery(q, boost);
    }
}
