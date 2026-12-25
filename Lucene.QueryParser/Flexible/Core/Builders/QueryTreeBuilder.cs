using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.QueryParsers.Flexible.Standard.Parser;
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

namespace Lucene.QueryParsers.Flexible.Core.Builders;

/// <summary>
/// <para>
/// This class should be used when there is a builder for each type of node.
/// </para>
/// <para>
/// The type of node may be defined in 2 different ways: - by the field name, when the node
/// implements the <see cref="IFieldableNode"/> interface - by its class, it keeps checking the class and
/// all the interfaces and classes this class implements/extends until it finds a builder for that
/// class/interface
/// </para>
/// <para>
/// This class always check if there is a builder for the field name before it checks for the node
/// class. So, field name builders have precedence over class builders.
/// </para>
/// <para>
/// When a builder is found for a node, it's called and the node is passed to the builder. If the
/// returned built object is not <c>null</c>, it's tagged on the node using the tag <see cref="QueryTreeBuilder.QUERY_TREE_BUILDER_TAGID"/>.
/// </para>
/// <para>
/// The children are usually built before the parent node. However, if a builder associated to a
/// node is an instance of <see cref="QueryTreeBuilder"/>, the node is delegated to this builder and it's
/// responsible to build the node and its children.
/// </para>
/// </summary>
/// <seealso cref="IQueryBuilder"/>
public class QueryTreeBuilder : IQueryBuilder
{
    /// <summary>
    /// This tag is used to tag the nodes in a query tree with the built objects produced from their
    /// own associated builder.
    /// </summary>
    public static readonly string QUERY_TREE_BUILDER_TAGID = typeof(QueryTreeBuilder).GetName();
    private Dictionary<Type, IQueryBuilder> queryNodeBuilders;
    private Dictionary<string, IQueryBuilder> fieldNameBuilders;
    /// <summary>
    /// <see cref="QueryTreeBuilder"/> constructor.
    /// </summary>
    public QueryTreeBuilder()
    {
    }

    /// <summary>
    /// Associates a field name with a builder.
    /// </summary>
    /// <param name = "fieldName">the field name</param>
    /// <param name = "builder">the builder to be associated</param>
    public virtual void SetBuilder(ICharSequence fieldName, IQueryBuilder builder)
    {
        if (this.fieldNameBuilders == null)
        {
            this.fieldNameBuilders = new Dictionary();
        }

        this.fieldNameBuilders.Put(fieldName.ToString(), builder);
    }

    /// <summary>
    /// Associates a class with a builder
    /// </summary>
    /// <param name = "queryNodeClass">the class</param>
    /// <param name = "builder">the builder to be associated</param>
    public virtual void SetBuilder(Type queryNodeClass, IQueryBuilder builder)
    {
        if (this.queryNodeBuilders == null)
        {
            this.queryNodeBuilders = new Dictionary();
        }

        this.queryNodeBuilders.Put(queryNodeClass, builder);
    }

    private void Process(IQueryNode node)
    {
        if (node != null)
        {
            IQueryBuilder builder = GetBuilder(node);
            if (!(builder is QueryTreeBuilder))
            {
                IList<IQueryNode> children = node.GetChildren();
                if (children != null)
                {
                    foreach (IQueryNode child in children)
                    {
                        Process(child);
                    }
                }
            }

            ProcessNode(node, builder);
        }
    }

    private IQueryBuilder GetBuilder(IQueryNode node)
    {
        IQueryBuilder builder = null;
        if (this.fieldNameBuilders != null && node is IFieldableNode fieldableNode)
        {
            CharSequence field = fieldableNode.GetField();
            if (field != null)
            {
                field = field.ToString();
            }

            builder = this.fieldNameBuilders[field];
        }

        if (builder == null && this.queryNodeBuilders != null)
        {
            Type clazz = node.GetType();
            do
            {
                builder = GetQueryBuilder(clazz);
                if (builder == null)
                {
                    Type[] classes = clazz.GetInterfaces();
                    foreach (Type actualClass in classes)
                    {
                        builder = GetQueryBuilder(actualClass);
                        if (builder != null)
                        {
                            break;
                        }
                    }
                }
            }
            while (builder == null && (clazz = clazz.GetSuperclass()) != null);
        }

        return builder;
    }

    private void ProcessNode(IQueryNode node, IQueryBuilder builder)
    {
        if (builder == null)
        {
            throw new QueryNodeException(new MessageImpl(QueryParserMessages.LUCENE_QUERY_CONVERSION_ERROR, node.ToQueryString(new EscapeQuerySyntaxImpl()), node.GetType().GetName()));
        }

        object obj = builder.Build(node);
        if (obj != null)
        {
            node.SetTag(QUERY_TREE_BUILDER_TAGID, obj);
        }
    }

    private IQueryBuilder GetQueryBuilder(Type clazz)
    {
        if (typeof(IQueryNode).IsAssignableFrom(clazz))
        {
            return this.queryNodeBuilders[clazz];
        }

        return null;
    }

    /// <summary>
    /// Builds some kind of object from a query tree. Each node in the query tree is built using an
    /// specific builder associated to it.
    /// </summary>
    /// <param name="queryNode">the query tree root node</param>
    /// <returns>the built object</returns>
    /// <exception cref="QueryNodeException">if some node builder throws a <see cref="QueryNodeException"/> or if there
    ///     is a node which had no builder associated to it</exception>
    public virtual object Build(IQueryNode queryNode)
    {
        Process(queryNode);
        return queryNode.GetTag(QUERY_TREE_BUILDER_TAGID);
    }
}
