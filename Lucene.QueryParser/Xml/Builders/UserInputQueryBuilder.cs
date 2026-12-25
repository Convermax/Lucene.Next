using System.Xml;
using Lucene.Analysis;
using Lucene.QueryParsers.Classic;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for queries parsed with <see cref="QueryParser"/>.
/// </summary>
public class UserInputQueryBuilder : IQueryBuilder
{
    private QueryParser unSafeParser;
    private Analyzer analyzer;
    private string defaultField;

    public UserInputQueryBuilder(QueryParser parser)
    {
        this.unSafeParser = parser;
    }

    public UserInputQueryBuilder(string defaultField, Analyzer analyzer)
    {
        this.analyzer = analyzer;
        this.defaultField = defaultField;
    }

    public virtual Query GetQuery(XmlElement e)
    {
        string text = DOMUtils.GetText(e);
        try
        {
            Query q;
            if (unSafeParser != null)
            {
                lock (unSafeParser)
                {
                    q = unSafeParser.Parse(text);
                }
            }
            else
            {
                string fieldName = DOMUtils.GetAttribute(e, "fieldName", defaultField);
                QueryParser parser = CreateQueryParser(fieldName, analyzer);
                q = parser.Parse(text);
            }

            float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
            return new BoostQuery(q, boost);
        }
        catch (Classic.ParseException e1)
        {
            throw new ParserException(e1.Message);
        }
    }

    protected virtual QueryParser CreateQueryParser(string fieldName, Analyzer analyzer)
    {
        return new QueryParser(fieldName, analyzer);
    }
}
