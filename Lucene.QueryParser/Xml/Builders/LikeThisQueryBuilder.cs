using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Queries.Mlt;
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

public class LikeThisQueryBuilder : QueryBuilder
{
    private static readonly int DEFAULT_MAX_QUERY_TERMS = 20;
    private static readonly int DEFAULT_MIN_TERM_FREQUENCY = 1;
    private static readonly float DEFAULT_PERCENT_TERMS_TO_MATCH = 30; // default is a 3rd of selected terms must match
    private readonly Analyzer analyzer;
    private readonly string[] defaultFieldNames;
    public LikeThisQueryBuilder(Analyzer analyzer, string[] defaultFieldNames)
    {
        this.analyzer = analyzer;
        this.defaultFieldNames = defaultFieldNames;
    }

    /* (non-Javadoc)
     * @see org.apache.lucene.xmlparser.QueryObjectBuilder#process(org.w3c.dom.Element)
     */
    public virtual Query GetQuery(Element e)
    {
        // a comma-delimited list of fields
        string fieldsList = e.GetAttribute("fieldNames");
        string[] fields = defaultFieldNames;
        if ((fieldsList != null) && (fieldsList.Trim().Length() > 0))
        {
            fields = fieldsList.Trim().Split(",");
            // trim the fieldnames
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i] = fields[i].Trim();
            }
        }

        // Parse any "stopWords" attribute
        // TODO MoreLikeThis needs to ideally have per-field stopWords lists - until then
        // I use all analyzers/fields to generate multi-field compatible stop list
        string stopWords = e.GetAttribute("stopWords");
        HashSet<string> stopWordsSet = null;
        if ((stopWords != null) && (fields != null))
        {
            stopWordsSet = new HashSet();
            foreach (string field in fields)
            {
                try
                {
                    using (TokenStream ts = analyzer.TokenStream(field, stopWords))
                    {
                        CharTermAttribute termAtt = ts.AddAttribute(typeof(CharTermAttribute));
                        ts.Reset();
                        while (ts.IncrementToken())
                        {
                            stopWordsSet.Add(termAtt.ToString());
                        }

                        ts.End();
                    }
                }
                catch (System.IO.IOException ioe)
                {
                    throw new ParserException("IoException parsing stop words list in " + GetType().GetName() + ":" + ioe.GetLocalizedMessage());
                }
            }
        }

        MoreLikeThisQuery mlt = new MoreLikeThisQuery(DOMUtils.GetText(e), fields, analyzer, fields[0]);
        mlt.SetMaxQueryTerms(DOMUtils.GetAttribute(e, "maxQueryTerms", DEFAULT_MAX_QUERY_TERMS));
        mlt.SetMinTermFrequency(DOMUtils.GetAttribute(e, "minTermFrequency", DEFAULT_MIN_TERM_FREQUENCY));
        mlt.SetPercentTermsToMatch(DOMUtils.GetAttribute(e, "percentTermsToMatch", DEFAULT_PERCENT_TERMS_TO_MATCH) / 100);
        mlt.SetStopWords(stopWordsSet);
        int minDocFreq = DOMUtils.GetAttribute(e, "minDocFreq", -1);
        if (minDocFreq >= 0)
        {
            mlt.SetMinDocFreq(minDocFreq);
        }

        Query q = mlt;
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        if (boost != 1F)
        {
            q = new BoostQuery(mlt, boost);
        }

        return q;
    }
}
