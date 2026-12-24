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

public class MultiFieldQueryNodeProcessor : QueryNodeProcessorImpl
{
    private bool processChildren = true;
    public MultiFieldQueryNodeProcessor()
    {
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        return node;
    }

    protected override void ProcessChildren(QueryNode queryTree)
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

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        if (node is FieldableNode)
        {
            this.processChildren = false;
            FieldableNode fieldNode = (FieldableNode)(node);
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
                        IList<QueryNode> children = new List(fields.Length);
                        children.Add(fieldNode);
                        for (int i = 1; i < fields.Length; i++)
                        {
                            try
                            {
                                fieldNode = (FieldableNode)(fieldNode.CloneTree());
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

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}
