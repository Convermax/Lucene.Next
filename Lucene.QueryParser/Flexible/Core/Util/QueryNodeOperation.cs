using Lucene.QueryParsers.Flexible.Core.Nodes;

namespace Lucene.QueryParsers.Flexible.Core.Util;

public sealed class QueryNodeOperation
{
    private QueryNodeOperation()
    {
    }

    private enum ANDOperation
    {
        Both,
        Q1,
        Q2,
        None
    }

    public static IQueryNode LogicalAnd(IQueryNode q1, IQueryNode q2)
    {
        if (q1 == null)
            return q2;
        if (q2 == null)
            return q1;

        ANDOperation op;
        if (q1 is AndQueryNode && q2 is AndQueryNode)
            op = ANDOperation.Both;
        else if (q1 is AndQueryNode)
            op = ANDOperation.Q1;
        else if (q2 is AndQueryNode)
            op = ANDOperation.Q2;
        else
            op = ANDOperation.None;

        IQueryNode result;
        switch (op)
        {
            case ANDOperation.None:
                IList<IQueryNode> children = new List<IQueryNode> { q1.CloneTree(), q2.CloneTree() };
                result = new AndQueryNode(children);
                return result;
            case ANDOperation.Q1:
                result = q1.CloneTree();
                result.Add(q2.CloneTree());
                return result;
            case ANDOperation.Q2:
                result = q2.CloneTree();
                result.Add(q1.CloneTree());
                return result;
            case ANDOperation.Both:
                result = q1.CloneTree();
                result.Add(q2.CloneTree().GetChildren());
                return result;
            default:
                return null;
        }
    }
}
