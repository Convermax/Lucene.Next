using System.Xml;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml;

public interface IQueryBuilder
{
    Query GetQuery(XmlElement e);
}
