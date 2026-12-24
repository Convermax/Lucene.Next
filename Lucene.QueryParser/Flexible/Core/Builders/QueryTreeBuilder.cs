using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Messages;
using Lucene.Queryparser.Flexible.Standard.Parser;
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

namespace Lucene.Queryparser.Flexible.Core.Builders;

public class QueryTreeBuilder : QueryBuilder
{
    /// <summary>
    /// This tag is used to tag the nodes in a query tree with the built objects produced from their
    /// own associated builder.
    /// </summary>
    public static readonly string QUERY_TREE_BUILDER_TAGID = typeof(QueryTreeBuilder).GetName();
    private Dictionary<Type, QueryBuilder> queryNodeBuilders;
    private Dictionary<string, QueryBuilder> fieldNameBuilders;
    /// <summary>
    /// {@link QueryTreeBuilder} constructor.
    /// </summary>
    public QueryTreeBuilder()
    {
    }

    /// <summary>
    /// Associates a field name with a builder.
    /// </summary>
    /// <param name = "fieldName">the field name</param>
    /// <param name = "builder">the builder to be associated</param>
    public virtual void SetBuilder(ICharSequence fieldName, QueryBuilder builder)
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
    public virtual void SetBuilder(Type queryNodeClass, QueryBuilder builder)
    {
        if (this.queryNodeBuilders == null)
        {
            this.queryNodeBuilders = new Dictionary();
        }

        this.queryNodeBuilders.Put(queryNodeClass, builder);
    }

    private void Process(QueryNode node)
    {
        if (node != null)
        {
            QueryBuilder builder = GetBuilder(node);
            if (!(builder is QueryTreeBuilder))
            {
                IList<QueryNode> children = node.GetChildren();
                if (children != null)
                {
                    foreach (QueryNode child in children)
                    {
                        Process(child);
                    }
                }
            }

            ProcessNode(node, builder);
        }
    }

    private QueryBuilder GetBuilder(QueryNode node)
    {
        QueryBuilder builder = null;
        if (this.fieldNameBuilders != null && node is FieldableNode fieldableNode)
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

    private void ProcessNode(QueryNode node, QueryBuilder builder)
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

    private QueryBuilder GetQueryBuilder(Type clazz)
    {
        if (typeof(QueryNode).IsAssignableFrom(clazz))
        {
            return this.queryNodeBuilders[clazz];
        }

        return null;
    }

    /// <summary>
    /// Builds some kind of object from a query tree. Each node in the query tree is built using an
    /// specific builder associated to it.
    /// </summary>
    /// <param name = "queryNode">the query tree root node</param>
    /// <returns>the built object</returns>
    /// <exception cref = "QueryNodeException">if some node builder throws a {@link QueryNodeException} or if there
    ///     is a node which had no builder associated to it</exception>
    public virtual object Build(QueryNode queryNode)
    {
        Process(queryNode);
        return queryNode.GetTag(QUERY_TREE_BUILDER_TAGID);
    }
}
