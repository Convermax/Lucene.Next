using System.Xml;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="BooleanQuery"/>.
/// </summary>
public class BooleanQueryBuilder : IQueryBuilder
{
    private readonly IQueryBuilder factory;

    public BooleanQueryBuilder(IQueryBuilder factory)
    {
        this.factory = factory;
    }

    public virtual Query GetQuery(XmlElement e)
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.SetMinimumNumberShouldMatch(DOMUtils.GetAttribute(e, "minimumNumberShouldMatch", 0));
        XmlNodeList nl = e.ChildNodes;
        int nlLen = nl.Count;
        for (int i = 0; i < nlLen; i++)
        {
            XmlNode node = nl[i];
            if (node.Name.Equals("Clause", StringComparison.Ordinal))
            {
                XmlElement clauseElem = (XmlElement)node;
                Occur occurs = GetOccursValue(clauseElem);
                XmlElement clauseQuery = DOMUtils.GetFirstChildOrFail(clauseElem);
                Query q = factory.GetQuery(clauseQuery);
                bq.Add(new BooleanClause(q, occurs));
            }
        }

        Query result = bq.Build();
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        if (boost != 1F)
        {
            result = new BoostQuery(result, boost);
        }

        return result;
    }

    internal static Occur GetOccursValue(XmlElement clauseElem)
    {
        string occs = clauseElem.GetAttribute("occurs");
        if (occs == null || "should".Equals(occs, StringComparison.OrdinalIgnoreCase))
        {
            return Occur.Should;
        }
        else if ("must".Equals(occs, StringComparison.OrdinalIgnoreCase))
        {
            return Occur.Must;
        }
        else if ("mustNot".Equals(occs, StringComparison.OrdinalIgnoreCase))
        {
            return Occur.MustNot;
        }
        else if ("filter".Equals(occs, StringComparison.Ordinal))
        {
            return Occur.Filter;
        }

        throw new ParserException("Invalid value for \"occurs\" attribute of clause:" + occs);
    }
}
