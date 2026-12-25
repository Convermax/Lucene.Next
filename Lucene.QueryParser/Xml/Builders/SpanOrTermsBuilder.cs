using System.Xml;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Queries.Spans;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="SpanOrQuery"/> created by analyzing text into span terms.
/// </summary>
public class SpanOrTermsBuilder : SpanBuilderBase
{
    private readonly Analyzer analyzer;

    public SpanOrTermsBuilder(Analyzer analyzer)
    {
        this.analyzer = analyzer;
    }

    public override SpanQuery GetSpanQuery(XmlElement e)
    {
        string fieldName = DOMUtils.GetAttributeWithInheritanceOrFail(e, "fieldName");
        string value = DOMUtils.GetNonBlankTextOrFail(e);
        List<SpanQuery> clausesList = new List<SpanQuery>();
        try
        {
            using TokenStream ts = analyzer.GetTokenStream(fieldName, value);
            ITermToBytesRefAttribute termAtt = ts.AddAttribute<ITermToBytesRefAttribute>(typeof(ITermToBytesRefAttribute));
            ts.Reset();
            while (ts.IncrementToken())
            {
                clausesList.Add(new SpanTermQuery(new Term(fieldName, termAtt.BytesRef)));
            }

            ts.End();
            return new SpanOrQuery(clausesList.ToArray());
        }
        catch (IOException ioe)
        {
            throw new ParserException("IOException parsing value:" + value, ioe);
        }
    }
}
