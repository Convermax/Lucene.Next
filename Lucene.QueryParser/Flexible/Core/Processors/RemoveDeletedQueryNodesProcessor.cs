using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;

namespace Lucene.QueryParsers.Flexible.Core.Processors;

/// <summary>
/// A <see cref="QueryNodeProcessorPipeline"/> class removes every instance of <see cref="DeletedQueryNode"/>
/// from a query node tree. If the resulting root node is a <see cref="DeletedQueryNode"/>, <see cref="MatchNoDocsQueryNode"/> is returned.
/// </summary>
public class RemoveDeletedQueryNodesProcessor : QueryNodeProcessorImpl
{
    public RemoveDeletedQueryNodesProcessor()
    {
    }

    public override IQueryNode Process(IQueryNode queryTree)
    {
        queryTree = base.Process(queryTree);
        if (queryTree is DeletedQueryNode && !(queryTree is MatchNoDocsQueryNode))
        {
            return new MatchNoDocsQueryNode();
        }

        return queryTree;
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (!node.IsLeaf())
        {
            IList<IQueryNode> children = node.GetChildren();
            bool removeBoolean = false;
            if (children == null || children.Count == 0)
            {
                removeBoolean = true;
            }
            else
            {
                removeBoolean = true;
                for (IEnumerator<IQueryNode> it = children.GetEnumerator(); it.HasNext();)
                {
                    if (!(it.Next() is DeletedQueryNode))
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
                children.Remove(i--);
            }
        }

        return children;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }
}
