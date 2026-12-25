using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Precedence.Processors;
using Lucene.QueryParsers.Flexible.Standard.Config;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.QueryParsers.Flexible.Standard.Parser;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Modifier = Lucene.QueryParsers.Flexible.Core.Nodes.Modifier;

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
/// <see cref="ModifierQueryNode"/> is <c>Modifier.ModNone</c>, becomes a <c>Modifier.ModReq</c>. For
/// default <see cref="BooleanQueryNode"/>, it checks the default operator is <c>Operator.And</c>, if it
/// is, the same operation when an <see cref="AndQueryNode"/> is found is applied to it. Each <see cref="BooleanQueryNode"/> which direct parent is also a <see cref="BooleanQueryNode"/> is removed (to ignore
/// the rules of precedence).
/// </para>
/// </summary>
/// <remarks>See <c>ConfigurationKeys.DefaultOperator</c></remarks>
/// <seealso cref="BooleanModifiersQueryNodeProcessor"/>
public class BooleanQuery2ModifierNodeProcessor : IQueryNodeProcessor
{
    internal static readonly string TagRemove = "remove";
    internal static readonly string TagModifier = "wrapWithModifier";
    internal static readonly string TagBooleanRoot = "booleanRoot";

    internal QueryConfigHandler queryConfigHandler;
    private readonly List<IQueryNode> childrenBuffer = new List<IQueryNode>();
    private bool usingAnd = false;

    public BooleanQuery2ModifierNodeProcessor()
    {
    }

    public virtual IQueryNode Process(IQueryNode queryTree)
    {
        Operator? op = QueryConfigHandler.Get(ConfigurationKeys.DefaultOperator);
        if (op == null)
        {
            throw new ArgumentException("StandardQueryConfigHandler.ConfigurationKeys.DEFAULT_OPERATOR should be set on the QueryConfigHandler");
        }

        this.usingAnd = StandardQueryConfigHandler.Operator.And == op.Value;
        return ProcessIteration(queryTree);
    }

    protected virtual void ProcessChildren(IQueryNode queryTree)
    {
        IList<IQueryNode> children = queryTree.GetChildren();
        if (children != null && children.Count > 0)
        {
            foreach (IQueryNode child in children)
            {
                ProcessIteration(child);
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
            if (node.ContainsTag(TagRemove))
            {
                FillChildrenBufferAndApplyModifiery(node);
            }
            else if (node.ContainsTag(TagModifier))
            {
                childrenBuffer.Add(ApplyModifier(node, (Modifier)node.GetTag(TagModifier)));
            }
            else
            {
                childrenBuffer.Add(node);
            }
        }
    }

    protected virtual IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node.ContainsTag(TagBooleanRoot))
        {
            this.childrenBuffer.Clear();
            FillChildrenBufferAndApplyModifiery(node);
            node.Set(childrenBuffer);
        }

        return node;
    }

    protected virtual IQueryNode PreProcessNode(IQueryNode node)
    {
        IQueryNode parent = node.Parent;
        if (node is BooleanQueryNode)
        {
            if (parent is BooleanQueryNode)
            {
                // no precedence
                node.SetTag(TagRemove, true);
            }
            else
            {
                node.SetTag(TagBooleanRoot, true);
            }
        }
        else if (parent is BooleanQueryNode)
        {
            if ((parent is AndQueryNode) || (usingAnd && IsDefaultBooleanQueryNode(parent)))
            {
                TagModifierButDoNotOverride(node, Modifier.ModReq);
            }
        }

        return node;
    }

    protected virtual bool IsDefaultBooleanQueryNode(IQueryNode toTest)
    {
        return toTest != null && typeof(BooleanQueryNode).Equals(toTest.GetType());
    }

    private IQueryNode ApplyModifier(IQueryNode node, Modifier mod)
    {
        // check if modifier is not already defined and is default
        if (!(node is ModifierQueryNode modNode))
        {
            return new BooleanModifierNode(node, mod);
        }
        else
        {
            if (modNode.Modifier == Modifier.ModNone)
            {
                return new ModifierQueryNode(modNode.Child, mod);
            }
        }

        return node;
    }

    protected virtual void TagModifierButDoNotOverride(IQueryNode node, Modifier mod)
    {
        if (node is ModifierQueryNode modNode)
        {
            if (modNode.Modifier == Modifier.ModNone)
            {
                node.SetTag(TagModifier, mod);
            }
        }
        else
        {
            node.SetTag(TagModifier, Modifier.ModReq);
        }
    }

    public virtual QueryConfigHandler QueryConfigHandler
    {
        get => queryConfigHandler;
        set => this.queryConfigHandler = value;
    }
}
