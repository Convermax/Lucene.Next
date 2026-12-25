using Lucene.QueryParsers.Flexible.Core.Nodes;

namespace Lucene.QueryParsers.Flexible.Core.Builders;

/// <summary>
/// This interface is used by implementors classes that builds some kind of object from a query tree.
/// </summary>
/// <seealso cref="QueryTreeBuilder"/>
public interface IQueryBuilder
{
    /// <summary>
    /// Builds some kind of object from a query tree.
    /// </summary>
    /// <param name="queryNode">the query tree root node</param>
    /// <returns>some object generated from the query tree</returns>
    object Build(IQueryNode queryNode);
}
