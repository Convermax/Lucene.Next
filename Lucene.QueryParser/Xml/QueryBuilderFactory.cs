using System.Xml;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml;

/// <summary>
/// A <see cref="IQueryBuilder"/> implementation that delegates to builders registered by XML node name.
/// </summary>
public class QueryBuilderFactory : IQueryBuilder
{
    internal readonly Dictionary<string, IQueryBuilder> builders = new Dictionary<string, IQueryBuilder>();

    public virtual Query GetQuery(XmlElement n)
    {
        IQueryBuilder builder = builders.GetValueOrDefault(n.Name);
        if (builder == null)
        {
            throw new ParserException("No QueryObjectBuilder defined for node " + n.Name);
        }

        return builder.GetQuery(n);
    }

    public virtual void AddBuilder(string nodeName, IQueryBuilder builder)
    {
        builders[nodeName] = builder;
    }

    public virtual IQueryBuilder GetQueryBuilder(string nodeName)
    {
        return builders.GetValueOrDefault(nodeName);
    }
}
