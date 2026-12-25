using System.Xml;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Queries.Mlt;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="MoreLikeThisQuery"/>.
/// </summary>
public class LikeThisQueryBuilder : IQueryBuilder
{
    private static readonly int DefaultMaxQueryTerms = 20;
    private static readonly int DefaultMinTermFrequency = 1;
    private static readonly float DefaultPercentTermsToMatch = 30;
    private readonly Analyzer analyzer;
    private readonly string[] defaultFieldNames;

    public LikeThisQueryBuilder(Analyzer analyzer, string[] defaultFieldNames)
    {
        this.analyzer = analyzer;
        this.defaultFieldNames = defaultFieldNames;
    }

    public virtual Query GetQuery(XmlElement e)
    {
        string fieldsList = e.GetAttribute("fieldNames");
        string[] fields = defaultFieldNames;
        if (fieldsList != null && fieldsList.Trim().Length > 0)
        {
            fields = fieldsList.Trim().Split(',');
            for (int i = 0; i < fields.Length; i++)
            {
                fields[i] = fields[i].Trim();
            }
        }

        string stopWords = e.GetAttribute("stopWords");
        HashSet<object> stopWordsSet = null;
        if (stopWords != null && fields != null)
        {
            stopWordsSet = new HashSet<object>();
            foreach (string field in fields)
            {
                try
                {
                    using TokenStream ts = analyzer.GetTokenStream(field, stopWords);
                    ICharTermAttribute termAtt = ts.AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
                    ts.Reset();
                    while (ts.IncrementToken())
                    {
                        stopWordsSet.Add(termAtt.ToString());
                    }

                    ts.End();
                }
                catch (IOException ioe)
                {
                    throw new ParserException("IoException parsing stop words list in " + GetType().GetName() + ":" + ioe.Message);
                }
            }
        }

        MoreLikeThisQuery mlt = new MoreLikeThisQuery(DOMUtils.GetText(e), fields, analyzer, fields[0]);
        mlt.MaxQueryTerms = DOMUtils.GetAttribute(e, "maxQueryTerms", DefaultMaxQueryTerms);
        mlt.MinTermFrequency = DOMUtils.GetAttribute(e, "minTermFrequency", DefaultMinTermFrequency);
        mlt.PercentTermsToMatch = DOMUtils.GetAttribute(e, "percentTermsToMatch", DefaultPercentTermsToMatch) / 100;
        mlt.StopWords = stopWordsSet;
        int minDocFreq = DOMUtils.GetAttribute(e, "minDocFreq", -1);
        if (minDocFreq >= 0)
        {
            mlt.MinDocFreq = minDocFreq;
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
