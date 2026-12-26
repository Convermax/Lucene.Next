using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Processors;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="DeletedQueryNode"/> represents a node that was deleted from the query node tree. It can be
/// removed from the tree using the <see cref="RemoveDeletedQueryNodesProcessor"/> processor.
/// </summary>
public class DeletedQueryNode : QueryNodeImpl
{
    public DeletedQueryNode()
    {
    }

    public override string ToQueryString(IEscapeQuerySyntax escaper)
    {
        return "[DELETEDCHILD]";
    }

    public override string ToString()
    {
        return "<deleted/>";
    }

    public override IQueryNode CloneTree()
    {
        return base.CloneTree();
    }
}
