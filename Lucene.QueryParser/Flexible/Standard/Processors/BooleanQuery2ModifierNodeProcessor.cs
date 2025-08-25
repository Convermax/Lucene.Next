using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Nodes;
using static Lucene.Queryparser.Flexible.Core.Nodes.ModifierQueryNode;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Precedence.Processors;
using Lucene.Queryparser.Flexible.Standard.Config;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
using Lucene.Queryparser.Flexible.Standard.Nodes;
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

namespace Lucene.Queryparser.Flexible.Standard.Processors;
public class BooleanQuery2ModifierNodeProcessor : QueryNodeProcessor
{
    internal static readonly string TAG_REMOVE = "remove";
    internal static readonly string TAG_MODIFIER = "wrapWithModifier";
    internal static readonly string TAG_BOOLEAN_ROOT = "booleanRoot";
    internal QueryConfigHandler queryConfigHandler;
    private readonly List<QueryNode> childrenBuffer = new List();
    private bool usingAnd = false;
    public BooleanQuery2ModifierNodeProcessor()
    {
    }

    public virtual QueryNode Process(QueryNode queryTree)
    {
        Operator op = GetQueryConfigHandler()[ConfigurationKeys.DEFAULT_OPERATOR];
        if (op == null)
        {
            throw new ArgumentException("StandardQueryConfigHandler.ConfigurationKeys.DEFAULT_OPERATOR should be set on the QueryConfigHandler");
        }

        this.usingAnd = StandardQueryConfigHandler.Operator.AND == op;
        return ProcessIteration(queryTree);
    }

    protected virtual void ProcessChildren(QueryNode queryTree)
    {
        IList<QueryNode> children = queryTree.GetChildren();
        if (children != null && children.Count > 0)
        {
            foreach (QueryNode child in children)
            {
                child = ProcessIteration(child);
            }
        }
    }

    private QueryNode ProcessIteration(QueryNode queryTree)
    {
        queryTree = PreProcessNode(queryTree);
        ProcessChildren(queryTree);
        queryTree = PostProcessNode(queryTree);
        return queryTree;
    }

    protected virtual void FillChildrenBufferAndApplyModifiery(QueryNode parent)
    {
        foreach (QueryNode node in parent.GetChildren())
        {
            if (node.ContainsTag(TAG_REMOVE))
            {
                FillChildrenBufferAndApplyModifiery(node);
            }
            else if (node.ContainsTag(TAG_MODIFIER))
            {
                childrenBuffer.Add(ApplyModifier(node, (Modifier)(node.GetTag(TAG_MODIFIER))));
            }
            else
            {
                childrenBuffer.Add(node);
            }
        }
    }

    protected virtual QueryNode PostProcessNode(QueryNode node)
    {
        if (node.ContainsTag(TAG_BOOLEAN_ROOT))
        {
            this.childrenBuffer.Clear();
            FillChildrenBufferAndApplyModifiery(node);
            node.Set(childrenBuffer);
        }

        return node;
    }

    protected virtual QueryNode PreProcessNode(QueryNode node)
    {
        QueryNode parent = node.GetParent();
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

    protected virtual bool IsDefaultBooleanQueryNode(QueryNode toTest)
    {
        return toTest != null && typeof(BooleanQueryNode).Equals(toTest.GetType());
    }

    private QueryNode ApplyModifier(QueryNode node, Modifier mod)
    {
        // check if modifier is not already defined and is default
        if (!(node is ModifierQueryNode))
        {
            return new BooleanModifierNode(node, mod);
        }
        else
        {
            ModifierQueryNode modNode = (ModifierQueryNode)(node);
            if (modNode.GetModifier() == Modifier.MOD_NONE)
            {
                return new ModifierQueryNode(modNode.GetChild(), mod);
            }
        }

        return node;
    }

    protected virtual void TagModifierButDoNotOverride(QueryNode node, Modifier mod)
    {
        if (node is ModifierQueryNode)
        {
            ModifierQueryNode modNode = (ModifierQueryNode)(node);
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