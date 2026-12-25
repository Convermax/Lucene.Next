using System.Xml;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="ConstantScoreQuery"/>.
/// </summary>
public class ConstantScoreQueryBuilder : IQueryBuilder
{
    private readonly QueryBuilderFactory queryFactory;

    public ConstantScoreQueryBuilder(QueryBuilderFactory queryFactory)
    {
        this.queryFactory = queryFactory;
    }

    public virtual Query GetQuery(XmlElement e)
    {
        XmlElement queryElem = DOMUtils.GetFirstChildOrFail(e);
        Query q = new ConstantScoreQuery(queryFactory.GetQuery(queryElem));
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        if (boost != 1F)
        {
            q = new BoostQuery(q, boost);
        }

        return q;
    }
}
