using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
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
/// <para>
/// This is a default implementation for the <see cref="IQueryNodeProcessor"/> interface, it's an abstract
/// class, so it should be extended by classes that want to process a <see cref="IQueryNode"/> tree.
/// </para>
/// <para>
/// This class process <see cref="IQueryNode"/>s from left to right in the tree. While it's walking down
/// the tree, for every node, <c>PreProcessNode(QueryNode)</c> is invoked. After a node's children
/// are processed, <c>PostProcessNode(QueryNode)</c> is invoked for that node. <c>SetChildrenOrder(IList)</c> is invoked before <c>PostProcessNode(QueryNode)</c> only if the node
/// has at least one child, in <c>SetChildrenOrder(IList)</c> the implementor might redefine the
/// children order or remove any children from the children list.
/// </para>
/// <para>
/// Here is an example about how it process the nodes:
/// </para>
/// <code>
///      a
///     / \
///    b   e
///   / \
///  c   d
/// </code>
/// <para>
/// Here is the order the methods would be invoked for the tree described above:
/// </para>
/// <code>
///      preProcessNode( a );
///      preProcessNode( b );
///      preProcessNode( c );
///      postProcessNode( c );
///      preProcessNode( d );
///      postProcessNode( d );
///      setChildrenOrder( bChildrenList );
///      postProcessNode( b );
///      preProcessNode( e );
///      postProcessNode( e );
///      setChildrenOrder( aChildrenList );
///      postProcessNode( a )
/// </code>
/// </summary>
/// <remarks>See <c>Lucene.QueryParsers.Flexible.Core.Processors.QueryNodeProcessor</c></remarks>
public abstract class QueryNodeProcessorImpl : IQueryNodeProcessor
{
    private List<ChildrenList> childrenListPool = new List();
    private QueryConfigHandler queryConfig;
    public QueryNodeProcessorImpl()
    {
    }

    public QueryNodeProcessorImpl(QueryConfigHandler queryConfigHandler)
    {
        this.queryConfig = queryConfigHandler;
    }

    public virtual IQueryNode Process(IQueryNode queryTree)
    {
        return ProcessIteration(queryTree);
    }

    private IQueryNode ProcessIteration(IQueryNode queryTree)
    {
        queryTree = PreProcessNode(queryTree);
        ProcessChildren(queryTree);
        queryTree = PostProcessNode(queryTree);
        return queryTree;
    }

    /// <summary>
    /// This method is called every time a child is processed.
    /// </summary>
    /// <param name = "queryTree">the query node child to be processed</param>
    /// <exception cref = "QueryNodeException">if something goes wrong during the query node processing</exception>
    protected virtual void ProcessChildren(IQueryNode queryTree)
    {
        IList<IQueryNode> children = queryTree.GetChildren();
        ChildrenList newChildren;
        if (children != null && children.Count > 0)
        {
            newChildren = AllocateChildrenList();
            try
            {
                foreach (IQueryNode child in children)
                {
                    child = ProcessIteration(child);
                    if (child == null)
                    {
                        throw new NullReferenceException();
                    }

                    newChildren.Add(child);
                }

                IList<IQueryNode> orderedChildrenList = SetChildrenOrder(newChildren);
                queryTree.Set(orderedChildrenList);
            }
            finally
            {
                newChildren.beingUsed = false;
            }
        }
    }

    private ChildrenList AllocateChildrenList()
    {
        ChildrenList list = null;
        foreach (ChildrenList auxList in this.childrenListPool)
        {
            if (!auxList.beingUsed)
            {
                list = auxList;
                list.Clear();
                break;
            }
        }

        if (list == null)
        {
            list = new ChildrenList();
            this.childrenListPool.Add(list);
        }

        list.beingUsed = true;
        return list;
    }

    /// <summary>
    /// For reference about this method check: <c>QueryNodeProcessor.SetQueryConfigHandler(QueryConfigHandler)</c>.
    /// </summary>
    /// <param name="queryConfigHandler">the query configuration handler to be set.</param>
    /// <remarks>See <c>QueryNodeProcessor.GetQueryConfigHandler()</c></remarks>
    /// <seealso cref="QueryConfigHandler"/>
    public virtual void SetQueryConfigHandler(QueryConfigHandler queryConfigHandler)
    {
        this.queryConfig = queryConfigHandler;
    }

    /// <summary>
    /// For reference about this method check: <c>QueryNodeProcessor.GetQueryConfigHandler()</c>.
    /// </summary>
    /// <returns>QueryConfigHandler the query configuration handler to be set.</returns>
    /// <remarks>See <c>QueryNodeProcessor.SetQueryConfigHandler(QueryConfigHandler)</c></remarks>
    /// <seealso cref="QueryConfigHandler"/>
    public virtual QueryConfigHandler GetQueryConfigHandler()
    {
        return this.queryConfig;
    }

    /// <summary>
    /// This method is invoked for every node when walking down the tree.
    /// </summary>
    /// <param name = "node">the query node to be pre-processed</param>
    /// <returns>a query node</returns>
    /// <exception cref = "QueryNodeException">if something goes wrong during the query node processing</exception>
    protected abstract IQueryNode PreProcessNode(IQueryNode node);
    /// <summary>
    /// This method is invoked for every node when walking up the tree.
    /// </summary>
    /// <param name = "node">node the query node to be post-processed</param>
    /// <returns>a query node</returns>
    /// <exception cref = "QueryNodeException">if something goes wrong during the query node processing</exception>
    protected abstract IQueryNode PostProcessNode(IQueryNode node);
    /// <summary>
    /// This method is invoked for every node that has at least on child. It's invoked right before
    /// <see cref="PostProcessNode(IQueryNode)"/> is invoked.
    /// </summary>
    /// <param name="children">the list containing all current node's children</param>
    /// <returns>a new list containing all children that should be set to the current node</returns>
    /// <exception cref="QueryNodeException">if something goes wrong during the query node processing</exception>
    protected abstract IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children);
    private class ChildrenList : List<IQueryNode>
    {
        internal bool beingUsed;
    }
}
