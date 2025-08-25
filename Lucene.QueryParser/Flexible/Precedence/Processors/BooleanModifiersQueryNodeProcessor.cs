using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
using static Lucene.Queryparser.Flexible.Core.Nodes.ModifierQueryNode;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Precedence;
using Lucene.Queryparser.Flexible.Standard.Config;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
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

namespace Lucene.Queryparser.Flexible.Precedence.Processors;
public class BooleanModifiersQueryNodeProcessor : QueryNodeProcessorImpl
{
    private List<QueryNode> childrenBuffer = new List();
    private bool usingAnd = false;
    public BooleanModifiersQueryNodeProcessor()
    {
    }

    public override QueryNode Process(QueryNode queryTree)
    {
        Operator op = GetQueryConfigHandler()[ConfigurationKeys.DEFAULT_OPERATOR];
        if (op == null)
        {
            throw new ArgumentException("StandardQueryConfigHandler.ConfigurationKeys.DEFAULT_OPERATOR should be set on the QueryConfigHandler");
        }

        this.usingAnd = StandardQueryConfigHandler.Operator.AND == op;
        return base.Process(queryTree);
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is AndQueryNode)
        {
            this.childrenBuffer.Clear();
            IList<QueryNode> children = node.GetChildren();
            foreach (QueryNode child in children)
            {
                this.childrenBuffer.Add(ApplyModifier(child, ModifierQueryNode.Modifier.MOD_REQ));
            }

            node.Set(this.childrenBuffer);
        }
        else if (this.usingAnd && node is BooleanQueryNode && !(node is OrQueryNode))
        {
            this.childrenBuffer.Clear();
            IList<QueryNode> children = node.GetChildren();
            foreach (QueryNode child in children)
            {
                this.childrenBuffer.Add(ApplyModifier(child, ModifierQueryNode.Modifier.MOD_REQ));
            }

            node.Set(this.childrenBuffer);
        }

        return node;
    }

    private QueryNode ApplyModifier(QueryNode node, ModifierQueryNode.Modifier mod)
    {
        // check if modifier is not already defined and is default
        if (!(node is ModifierQueryNode))
        {
            return new ModifierQueryNode(node, mod);
        }
        else
        {
            ModifierQueryNode modNode = (ModifierQueryNode)(node);
            if (modNode.GetModifier() == ModifierQueryNode.Modifier.MOD_NONE)
            {
                return new ModifierQueryNode(modNode.GetChild(), mod);
            }
        }

        return node;
    }

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}