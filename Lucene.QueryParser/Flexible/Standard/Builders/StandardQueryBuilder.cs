using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Builders;

/// <summary>
/// This interface should be implemented by every class that wants to build <see cref="Query"/> objects
/// from <see cref="IQueryNode"/> objects.
/// </summary>
/// <seealso cref="IQueryBuilder"/>
/// <seealso cref="QueryTreeBuilder"/>
public interface IStandardQueryBuilder : IQueryBuilder
{
    new Query Build(IQueryNode queryNode);
}
