using System.Xml;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for a <see cref="BooleanQuery"/> of analyzed <see cref="TermQuery"/> clauses.
/// </summary>
public class TermsQueryBuilder : IQueryBuilder
{
    private readonly Analyzer analyzer;

    public TermsQueryBuilder(Analyzer analyzer)
    {
        this.analyzer = analyzer;
    }

    public virtual Query GetQuery(XmlElement e)
    {
        string fieldName = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string text = DOMUtils.GetNonBlankTextOrFail(e);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.SetMinimumNumberShouldMatch(DOMUtils.GetAttribute(e, "minimumNumberShouldMatch", 0));
        try
        {
            using TokenStream ts = analyzer.GetTokenStream(fieldName, text);
            ITermToBytesRefAttribute termAtt = ts.AddAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
            ts.Reset();
            while (ts.IncrementToken())
            {
                Term term = new Term(fieldName, termAtt.BytesRef);
                bq.Add(new BooleanClause(new TermQuery(term), Occur.Should));
            }

            ts.End();
        }
        catch (IOException ioe)
        {
            throw new Exception("Error constructing terms from index:" + ioe, ioe);
        }

        Query q = bq.Build();
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        return new BoostQuery(q, boost);
    }
}
