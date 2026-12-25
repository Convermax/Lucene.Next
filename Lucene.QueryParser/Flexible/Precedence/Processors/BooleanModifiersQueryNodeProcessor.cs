using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using static Lucene.QueryParsers.Flexible.Core.Nodes.ModifierQueryNode;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Precedence;
using Lucene.QueryParsers.Flexible.Standard.Config;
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

namespace Lucene.QueryParsers.Flexible.Precedence.Processors;

/// <summary>
/// <para>
/// This processor is used to apply the correct <see cref="ModifierQueryNode"/> to <see cref="BooleanQueryNode"/>s children.
/// </para>
/// <para>
/// It walks through the query node tree looking for <see cref="BooleanQueryNode"/>s. If an <see cref="AndQueryNode"/> is found, every child, which is not a <see cref="ModifierQueryNode"/> or the <see cref="ModifierQueryNode"/> is <c>Modifier.MOD_NONE</c>, becomes a <c>Modifier.MOD_REQ</c>. For any
/// other <see cref="BooleanQueryNode"/> which is not an <see cref="OrQueryNode"/>, it checks the default
/// operator is <c>Operator.AND</c>, if it is, the same operation when an <see cref="AndQueryNode"/> is
/// found is applied to it.
/// </para>
/// </summary>
/// <remarks>
/// <para>See <c>ConfigurationKeys.DEFAULT_OPERATOR</c></para>
/// <para>See <c>PrecedenceQueryParser.SetDefaultOperator</c></para>
/// </remarks>
public class BooleanModifiersQueryNodeProcessor : QueryNodeProcessorImpl
{
    private List<IQueryNode> childrenBuffer = new List();
    private bool usingAnd = false;
    public BooleanModifiersQueryNodeProcessor()
    {
    }

    public override IQueryNode Process(IQueryNode queryTree)
    {
        Operator op = GetQueryConfigHandler()[ConfigurationKeys.DEFAULT_OPERATOR];
        if (op == null)
        {
            throw new ArgumentException("StandardQueryConfigHandler.ConfigurationKeys.DEFAULT_OPERATOR should be set on the QueryConfigHandler");
        }

        this.usingAnd = StandardQueryConfigHandler.Operator.AND == op;
        return base.Process(queryTree);
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is AndQueryNode)
        {
            this.childrenBuffer.Clear();
            IList<IQueryNode> children = node.GetChildren();
            foreach (IQueryNode child in children)
            {
                this.childrenBuffer.Add(ApplyModifier(child, ModifierQueryNode.Modifier.MOD_REQ));
            }

            node.Set(this.childrenBuffer);
        }
        else if (this.usingAnd && node is BooleanQueryNode && !(node is OrQueryNode))
        {
            this.childrenBuffer.Clear();
            IList<IQueryNode> children = node.GetChildren();
            foreach (IQueryNode child in children)
            {
                this.childrenBuffer.Add(ApplyModifier(child, ModifierQueryNode.Modifier.MOD_REQ));
            }

            node.Set(this.childrenBuffer);
        }

        return node;
    }

    private IQueryNode ApplyModifier(IQueryNode node, ModifierQueryNode.Modifier mod)
    {
        // check if modifier is not already defined and is default
        if (!(node is ModifierQueryNode modNode))
        {
            return new ModifierQueryNode(node, mod);
        }
        else
        {
            if (modNode.GetModifier() == ModifierQueryNode.Modifier.MOD_NONE)
            {
                return new ModifierQueryNode(modNode.GetChild(), mod);
            }
        }

        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
