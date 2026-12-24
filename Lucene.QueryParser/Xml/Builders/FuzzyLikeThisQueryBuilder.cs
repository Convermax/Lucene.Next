using Lucene.Analysis;
using Lucene.Queryparser.Xml;
using Lucene.Sandbox.Queries;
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

public class FuzzyLikeThisQueryBuilder : QueryBuilder
{
    private static readonly int DEFAULT_MAX_NUM_TERMS = 50;
    private static readonly float DEFAULT_MIN_SIMILARITY = FuzzyQuery.defaultMaxEdits;
    private static readonly int DEFAULT_PREFIX_LENGTH = 1;
    private static readonly bool DEFAULT_IGNORE_TF = false;
    private readonly Analyzer analyzer;
    public FuzzyLikeThisQueryBuilder(Analyzer analyzer)
    {
        this.analyzer = analyzer;
    }

    public virtual Query GetQuery(Element e)
    {
        NodeList nl = e.GetElementsByTagName("Field");
        int maxNumTerms = DOMUtils.GetAttribute(e, "maxNumTerms", DEFAULT_MAX_NUM_TERMS);
        FuzzyLikeThisQuery fbq = new FuzzyLikeThisQuery(maxNumTerms, analyzer);
        fbq.SetIgnoreTF(DOMUtils.GetAttribute(e, "ignoreTF", DEFAULT_IGNORE_TF));
        int nlLen = nl.GetLength();
        for (int i = 0; i < nlLen; i++)
        {
            Element fieldElem = (Element)(nl.Item(i));
            float minSimilarity = DOMUtils.GetAttribute(fieldElem, "minSimilarity", DEFAULT_MIN_SIMILARITY);
            int prefixLength = DOMUtils.GetAttribute(fieldElem, "prefixLength", DEFAULT_PREFIX_LENGTH);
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
