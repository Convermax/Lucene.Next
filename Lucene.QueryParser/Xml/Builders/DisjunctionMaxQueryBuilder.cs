using System.Xml;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// Builder for <see cref="DisjunctionMaxQuery"/>.
/// </summary>
public class DisjunctionMaxQueryBuilder : IQueryBuilder
{
    private readonly IQueryBuilder factory;

    public DisjunctionMaxQueryBuilder(IQueryBuilder factory)
    {
        this.factory = factory;
    }

    public virtual Query GetQuery(XmlElement e)
    {
        float tieBreaker = DOMUtils.GetAttribute(e, "tieBreaker", 0.0F);
        List<Query> disjuncts = new List<Query>();
        XmlNodeList nl = e.ChildNodes;
        int nlLen = nl.Count;
        for (int i = 0; i < nlLen; i++)
        {
            XmlNode node = nl[i];
            if (node is XmlElement queryElem)
            {
                disjuncts.Add(factory.GetQuery(queryElem));
            }
        }

        Query q = new DisjunctionMaxQuery(disjuncts, tieBreaker);
        float boost = DOMUtils.GetAttribute(e, "boost", 1.0F);
        if (boost != 1F)
        {
            q = new BoostQuery(q, boost);
        }

        return q;
    }
}
