using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Flexible.Core.Processors;

public class RemoveDeletedQueryNodesProcessor : QueryNodeProcessorImpl
{
    public RemoveDeletedQueryNodesProcessor()
    {
    }

    public override QueryNode Process(QueryNode queryTree)
    {
        queryTree = base.Process(queryTree);
        if (queryTree is DeletedQueryNode && !(queryTree is MatchNoDocsQueryNode))
        {
            return new MatchNoDocsQueryNode();
        }

        return queryTree;
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (!node.IsLeaf())
        {
            IList<QueryNode> children = node.GetChildren();
            bool removeBoolean = false;
            if (children == null || children.Count == 0)
            {
                removeBoolean = true;
            }
            else
            {
                removeBoolean = true;
                for (IEnumerator<QueryNode> it = children.GetEnumerator(); it.HasNext();)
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

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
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

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }
}
