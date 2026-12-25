using Lucene.QueryParsers.Flexible.Core.Nodes;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// <see cref="IQueryNode"/> for clauses that are synonym of each other.
/// </summary>
public class SynonymQueryNode : BooleanQueryNode
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SynonymQueryNode(IList<IQueryNode> clauses) : base(clauses)
    {
    }
}
