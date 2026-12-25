using Lucene.Analysis;
using Lucene.QueryParsers.Xml;
using Lucene.Sandbox.Queries;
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
/// Builder for <c>FuzzyLikeThisQuery</c>
/// </summary>
public class FuzzyLikeThisQueryBuilder : IQueryBuilder
{
    private static readonly int DefaultMaxNumTerms = 50;
    private static readonly float DefaultMinSimilarity = FuzzyQuery.defaultMaxEdits;
    private static readonly int DefaultPrefixLength = 1;
    private static readonly bool DefaultIgnoreTf = false;
    private readonly Analyzer analyzer;
    public FuzzyLikeThisQueryBuilder(Analyzer analyzer)
    {
        this.analyzer = analyzer;
    }

    public virtual Query GetQuery(Element e)
    {
        NodeList nl = e.GetElementsByTagName("Field");
        int maxNumTerms = DOMUtils.GetAttribute(e, "maxNumTerms", DefaultMaxNumTerms);
        FuzzyLikeThisQuery fbq = new FuzzyLikeThisQuery(maxNumTerms, analyzer);
        fbq.SetIgnoreTF(DOMUtils.GetAttribute(e, "ignoreTF", DefaultIgnoreTf));
        int nlLen = nl.GetLength();
        for (int i = 0; i < nlLen; i++)
        {
            Element fieldElem = (Element)(nl.Item(i));
            float minSimilarity = DOMUtils.GetAttribute(fieldElem, "minSimilarity", DefaultMinSimilarity);
            int prefixLength = DOMUtils.GetAttribute(fieldElem, "prefixLength", DefaultPrefixLength);
            string fieldName = DOMUtils.GetAttributeWithInheritance(fieldElem, "fieldName");
            string value = DOMUtils.GetText(fieldElem);
            fbq.AddTerms(value, fieldName, minSimilarity, prefixLength);
        }

        Query q = fbq;
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        if (boost != 1F)
        {
            q = new BoostQuery(fbq, boost);
        }

        return q;
    }
}
