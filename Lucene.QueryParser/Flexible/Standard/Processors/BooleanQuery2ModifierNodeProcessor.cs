using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using static Lucene.QueryParsers.Flexible.Core.Nodes.ModifierQueryNode;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Precedence.Processors;
using Lucene.QueryParsers.Flexible.Standard.Config;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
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

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// <para>
/// This processor is used to apply the correct <see cref="ModifierQueryNode"/> to <see cref="BooleanQueryNode"/>s children. This is a variant of <see cref="BooleanModifiersQueryNodeProcessor"/>
/// which ignores precedence.
/// </para>
/// <para>
/// The <see cref="StandardSyntaxParser"/> knows the rules of precedence, but lucene does not. e.g.
/// <c>(A AND B OR C AND D)</c> ist treated like <c>(+A +B +C +D)</c>.
/// </para>
/// <para>
/// This processor walks through the query node tree looking for <see cref="BooleanQueryNode"/>s. If an
/// <see cref="AndQueryNode"/> is found, every child, which is not a <see cref="ModifierQueryNode"/> or the
/// <see cref="ModifierQueryNode"/> is <c>Modifier.MOD_NONE</c>, becomes a <c>Modifier.MOD_REQ</c>. For
/// default <see cref="BooleanQueryNode"/>, it checks the default operator is <c>Operator.AND</c>, if it
/// is, the same operation when an <see cref="AndQueryNode"/> is found is applied to it. Each <see cref="BooleanQueryNode"/> which direct parent is also a <see cref="BooleanQueryNode"/> is removed (to ignore
/// the rules of precedence).
/// </para>
/// </summary>
/// <remarks>See <c>ConfigurationKeys.DEFAULT_OPERATOR</c></remarks>
/// <seealso cref="BooleanModifiersQueryNodeProcessor"/>
public class BooleanQuery2ModifierNodeProcessor : IQueryNodeProcessor
{
    internal static readonly string TAG_REMOVE = "remove";
    internal static readonly string TAG_MODIFIER = "wrapWithModifier";
    internal static readonly string TAG_BOOLEAN_ROOT = "booleanRoot";
    internal QueryConfigHandler queryConfigHandler;
    private readonly List<IQueryNode> childrenBuffer = new List();
    private bool usingAnd = false;
    public BooleanQuery2ModifierNodeProcessor()
    {
    }

    public virtual IQueryNode Process(IQueryNode queryTree)
    {
        Operator op = GetQueryConfigHandler()[ConfigurationKeys.DEFAULT_OPERATOR];
        if (op == null)
        {
            throw new ArgumentException("StandardQueryConfigHandler.ConfigurationKeys.DEFAULT_OPERATOR should be set on the QueryConfigHandler");
        }

        this.usingAnd = StandardQueryConfigHandler.Operator.AND == op;
        return ProcessIteration(queryTree);
    }

    protected virtual void ProcessChildren(IQueryNode queryTree)
    {
        IList<IQueryNode> children = queryTree.GetChildren();
        if (children != null && children.Count > 0)
        {
            foreach (IQueryNode child in children)
            {
                child = ProcessIteration(child);
            }
        }
    }

    private IQueryNode ProcessIteration(IQueryNode queryTree)
    {
        queryTree = PreProcessNode(queryTree);
        ProcessChildren(queryTree);
        queryTree = PostProcessNode(queryTree);
        return queryTree;
    }

    protected virtual void FillChildrenBufferAndApplyModifiery(IQueryNode parent)
    {
        foreach (IQueryNode node in parent.GetChildren())
        {
            if (node.ContainsTag(TAG_REMOVE))
            {
                FillChildrenBufferAndApplyModifiery(node);
            }
            else if (node.ContainsTag(TAG_MODIFIER))
            {
                childrenBuffer.Add(ApplyModifier(node, (ModifierQueryNode.Modifier)(node.GetTag(TAG_MODIFIER))));
            }
            else
            {
                childrenBuffer.Add(node);
            }
        }
    }

    protected virtual IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node.ContainsTag(TAG_BOOLEAN_ROOT))
        {
            this.childrenBuffer.Clear();
            FillChildrenBufferAndApplyModifiery(node);
            node.Set(childrenBuffer);
        }

        return node;
    }

    protected virtual IQueryNode PreProcessNode(IQueryNode node)
    {
        IQueryNode parent = node.GetParent();
        if (node is BooleanQueryNode)
        {
            if (parent is BooleanQueryNode)
            {
                // no precedence
                node.SetTag(TAG_REMOVE, true);
            }
            else
            {
                node.SetTag(TAG_BOOLEAN_ROOT, true);
            }
        }
        else if (parent is BooleanQueryNode)
        {
            if ((parent is AndQueryNode) || (usingAnd && IsDefaultBooleanQueryNode(parent)))
            {
                TagModifierButDoNotOverride(node, ModifierQueryNode.Modifier.MOD_REQ);
            }
        }

        return node;
    }

    protected virtual bool IsDefaultBooleanQueryNode(IQueryNode toTest)
    {
        return toTest != null && typeof(BooleanQueryNode).Equals(toTest.GetType());
    }

    private IQueryNode ApplyModifier(IQueryNode node, ModifierQueryNode.Modifier mod)
    {
        // check if modifier is not already defined and is default
        if (!(node is ModifierQueryNode modNode))
        {
            return new BooleanModifierNode(node, mod);
        }
        else
        {
            if (modNode.GetModifier() == Modifier.MOD_NONE)
            {
                return new ModifierQueryNode(modNode.GetChild(), mod);
            }
        }

        return node;
    }

    protected virtual void TagModifierButDoNotOverride(IQueryNode node, ModifierQueryNode.Modifier mod)
    {
        if (node is ModifierQueryNode modNode)
        {
            if (modNode.GetModifier() == Modifier.MOD_NONE)
            {
                node.SetTag(TAG_MODIFIER, mod);
            }
        }
        else
        {
            node.SetTag(TAG_MODIFIER, ModifierQueryNode.Modifier.MOD_REQ);
        }
    }

    public virtual void SetQueryConfigHandler(QueryConfigHandler queryConfigHandler)
    {
        this.queryConfigHandler = queryConfigHandler;
    }

    public virtual QueryConfigHandler GetQueryConfigHandler()
    {
        return queryConfigHandler;
    }
}
