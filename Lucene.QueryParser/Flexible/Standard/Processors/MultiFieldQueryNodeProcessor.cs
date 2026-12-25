using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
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
/// This processor is used to expand terms so the query looks for the same term in different fields.
/// It also boosts a query based on its field. <br/>
/// <br/>
/// This processor looks for every <see cref="IFieldableNode"/> contained in the query node tree. If a
/// <see cref="IFieldableNode"/> is found, it checks if there is a <c>ConfigurationKeys.MULTI_FIELDS</c>
/// defined in the <see cref="QueryConfigHandler"/>. If there is, the <see cref="IFieldableNode"/> is cloned N
/// times and the clones are added to a <see cref="BooleanQueryNode"/> together with the original node. N
/// is defined by the number of fields that it will be expanded to. The <see cref="BooleanQueryNode"/> is
/// returned.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.MULTI_FIELDS</c></remarks>
public class MultiFieldQueryNodeProcessor : QueryNodeProcessorImpl
{
    private bool processChildren = true;
    public MultiFieldQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override void ProcessChildren(IQueryNode queryTree)
    {
        if (this.processChildren)
        {
            base.ProcessChildren(queryTree);
        }
        else
        {
            this.processChildren = true;
        }
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        if (node is IFieldableNode)
        {
            this.processChildren = false;
            IFieldableNode fieldNode = (IFieldableNode)(node);
            if (fieldNode.GetField() == null)
            {
                ICharSequence[] fields = GetQueryConfigHandler()[ConfigurationKeys.MULTI_FIELDS];
                if (fields == null)
                {
                    throw new ArgumentException("StandardQueryConfigHandler.ConfigurationKeys.MULTI_FIELDS should be set on the QueryConfigHandler");
                }

                if (fields.Length > 0)
                {
                    fieldNode.SetField(fields[0]);
                    if (fields.Length == 1)
                    {
                        return fieldNode;
                    }
                    else
                    {
                        IList<IQueryNode> children = new List(fields.Length);
                        children.Add(fieldNode);
                        for (int i = 1; i < fields.Length; i++)
                        {
                            try
                            {
                                fieldNode = (IFieldableNode)(fieldNode.CloneTree());
                                fieldNode.SetField(fields[i]);
                                children.Add(fieldNode);
                            }
                            catch (CloneNotSupportedException e)
                            {
                                throw new Exception(e);
                            }
                        }

                        return new GroupQueryNode(new OrQueryNode(children));
                    }
                }
            }
        }

        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
