using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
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

public abstract class QueryNodeProcessorImpl : QueryNodeProcessor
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

    public virtual QueryNode Process(QueryNode queryTree)
    {
        return ProcessIteration(queryTree);
    }

    private QueryNode ProcessIteration(QueryNode queryTree)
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
    protected virtual void ProcessChildren(QueryNode queryTree)
    {
        IList<QueryNode> children = queryTree.GetChildren();
        ChildrenList newChildren;
        if (children != null && children.Count > 0)
        {
            newChildren = AllocateChildrenList();
            try
            {
                foreach (QueryNode child in children)
                {
                    child = ProcessIteration(child);
                    if (child == null)
                    {
                        throw new NullReferenceException();
                    }

                    newChildren.Add(child);
                }

                IList<QueryNode> orderedChildrenList = SetChildrenOrder(newChildren);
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
    /// For reference about this method check: {@link
    /// QueryNodeProcessor#setQueryConfigHandler(QueryConfigHandler)}.
    /// </summary>
    /// <param name = "queryConfigHandler">the query configuration handler to be set.</param>
    /// <remarks>
    /// @seeQueryNodeProcessor#getQueryConfigHandler()
    /// @seeQueryConfigHandler
    /// </remarks>
    public virtual void SetQueryConfigHandler(QueryConfigHandler queryConfigHandler)
    {
        this.queryConfig = queryConfigHandler;
    }

    /// <summary>
    /// For reference about this method check: {@link QueryNodeProcessor#getQueryConfigHandler()}.
    /// </summary>
    /// <returns>QueryConfigHandler the query configuration handler to be set.</returns>
    /// <remarks>
    /// @seeQueryNodeProcessor#setQueryConfigHandler(QueryConfigHandler)
    /// @seeQueryConfigHandler
    /// </remarks>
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
    protected abstract QueryNode PreProcessNode(QueryNode node);
    /// <summary>
    /// This method is invoked for every node when walking up the tree.
    /// </summary>
    /// <param name = "node">node the query node to be post-processed</param>
    /// <returns>a query node</returns>
    /// <exception cref = "QueryNodeException">if something goes wrong during the query node processing</exception>
    protected abstract QueryNode PostProcessNode(QueryNode node);
    /// <summary>
    /// This method is invoked for every node that has at least on child. It's invoked right before
    /// {@link #postProcessNode(QueryNode)} is invoked.
    /// </summary>
    /// <param name = "children">the list containing all current node's children</param>
    /// <returns>a new list containing all children that should be set to the current node</returns>
    /// <exception cref = "QueryNodeException">if something goes wrong during the query node processing</exception>
    protected abstract IList<QueryNode> SetChildrenOrder(IList<QueryNode> children);
    private class ChildrenList : List<QueryNode>
    {
        internal bool beingUsed;
    }
}
