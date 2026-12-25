using Lucene.QueryParsers.Flexible.Core.Nodes;

namespace Lucene.QueryParsers.Flexible.Core.Processors;

public class RemoveDeletedQueryNodesProcessor : QueryNodeProcessorImpl
{
    public RemoveDeletedQueryNodesProcessor()
    {
    }

    public override IQueryNode Process(IQueryNode queryTree)
    {
        queryTree = base.Process(queryTree);
        if (queryTree is DeletedQueryNode && queryTree is not MatchNoDocsQueryNode)
        {
            return new MatchNoDocsQueryNode();
        }

        return queryTree;
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (!node.IsLeaf)
        {
            IList<IQueryNode> children = node.GetChildren();
            bool removeBoolean;
            if (children == null || children.Count == 0)
            {
                removeBoolean = true;
            }
            else
            {
                removeBoolean = true;
                foreach (IQueryNode child in children)
                {
                    if (child is not DeletedQueryNode)
                    {
                        removeBoolean = false;
                        break;
                    }
                }
            }

            if (removeBoolean)
            {
                return new DeletedQueryNode();
            }
        }

        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        for (int i = 0; i < children.Count; i++)
        {
            if (children[i] is DeletedQueryNode)
            {
                children.RemoveAt(i--);
            }
        }

        return children;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }
}
