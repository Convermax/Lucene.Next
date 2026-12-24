using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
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

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor removes every <see cref="QueryNode"/> that is not a leaf and has not children. If after
/// processing the entire tree the root node is not a leaf and has no children, a <see cref="MatchNoDocsQueryNode"/> object is returned. <br/>
/// This processor is used at the end of a pipeline to avoid invalid query node tree structures like
/// a <see cref="GroupQueryNode"/> or <see cref="ModifierQueryNode"/> with no children.
/// </summary>
/// <seealso cref="QueryNode"/>
/// <seealso cref="MatchNoDocsQueryNode"/>
public class RemoveEmptyNonLeafQueryNodeProcessor : QueryNodeProcessorImpl
{
    private readonly Collection<QueryNode> childrenBuffer = new List();
    public RemoveEmptyNonLeafQueryNodeProcessor()
    {
    }

    public override QueryNode Process(QueryNode queryTree)
    {
        queryTree = base.Process(queryTree);
        if (!queryTree.IsLeaf())
        {
            IList<QueryNode> children = queryTree.GetChildren();
            if (children == null || children.Count == 0)
            {
                return new MatchNoDocsQueryNode();
            }
        }

        return queryTree;
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        return node;
    }

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        try
        {
            foreach (QueryNode child in children)
            {
                if (!child.IsLeaf())
                {
                    IList<QueryNode> grandChildren = child.GetChildren();
                    if (grandChildren != null && grandChildren.Count > 0)
                    {
                        this.childrenBuffer.Add(child);
                    }
                }
                else
                {
                    this.childrenBuffer.Add(child);
                }
            }

            children.Clear();
            children.AddAll(this.childrenBuffer);
        }
        finally
        {
            this.childrenBuffer.Clear();
        }

        return children;
    }
}
