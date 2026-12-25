using System.Xml;
using Lucene.Queries.Spans;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml.Builders;

/// <summary>
/// A <see cref="ISpanQueryBuilder"/> implementation that delegates to span builders registered by XML node name.
/// </summary>
public class SpanQueryBuilderFactory : ISpanQueryBuilder
{
    private readonly Dictionary<string, ISpanQueryBuilder> builders = new Dictionary<string, ISpanQueryBuilder>();

    public virtual Query GetQuery(XmlElement e)
    {
        return GetSpanQuery(e);
    }

    public virtual void AddBuilder(string nodeName, ISpanQueryBuilder builder)
    {
        builders[nodeName] = builder;
    }

    public virtual SpanQuery GetSpanQuery(XmlElement e)
    {
        ISpanQueryBuilder builder = builders.GetValueOrDefault(e.Name);
        if (builder == null)
        {
            throw new ParserException("No SpanQueryObjectBuilder defined for node " + e.Name);
        }

        return builder.GetSpanQuery(e);
    }
}
