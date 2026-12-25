using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Config;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
using Modifier = Lucene.QueryParsers.Flexible.Core.Nodes.Modifier;

namespace Lucene.QueryParsers.Flexible.Precedence.Processors;

/// <summary>
/// <para>
/// This processor is used to apply the correct <see cref="ModifierQueryNode"/> to <see cref="BooleanQueryNode"/>s children.
/// </para>
/// <para>
/// It walks through the query node tree looking for <see cref="BooleanQueryNode"/>s. If an <see cref="AndQueryNode"/> is found, every child, which is not a <see cref="ModifierQueryNode"/> or the <see cref="ModifierQueryNode"/> is <c>Modifier.ModNone</c>, becomes a <c>Modifier.ModReq</c>. For any
/// other <see cref="BooleanQueryNode"/> which is not an <see cref="OrQueryNode"/>, it checks the default
/// operator is <c>Operator.AND</c>, if it is, the same operation when an <see cref="AndQueryNode"/> is
/// found is applied to it.
/// </para>
/// </summary>
/// <remarks>
/// <para>See <c>ConfigurationKeys.DefaultOperator</c></para>
/// <para>See <c>PrecedenceQueryParser.SetDefaultOperator</c></para>
/// </remarks>
public class BooleanModifiersQueryNodeProcessor : QueryNodeProcessorImpl
{
    private List<IQueryNode> childrenBuffer = new List<IQueryNode>();
    private bool usingAnd = false;
    public BooleanModifiersQueryNodeProcessor()
    {
    }

    public override IQueryNode Process(IQueryNode queryTree)
    {
        Operator? op = QueryConfigHandler.Get(ConfigurationKeys.DefaultOperator);
        if (op == null)
        {
            throw new ArgumentException("StandardQueryConfigHandler.ConfigurationKeys.DEFAULT_OPERATOR should be set on the QueryConfigHandler");
        }

        this.usingAnd = StandardQueryConfigHandler.Operator.And == op;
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
                this.childrenBuffer.Add(ApplyModifier(child, Modifier.ModReq));
            }

            node.Set(this.childrenBuffer);
        }
        else if (this.usingAnd && node is BooleanQueryNode && !(node is OrQueryNode))
        {
            this.childrenBuffer.Clear();
            IList<IQueryNode> children = node.GetChildren();
            foreach (IQueryNode child in children)
            {
                this.childrenBuffer.Add(ApplyModifier(child, Modifier.ModReq));
            }

            node.Set(this.childrenBuffer);
        }

        return node;
    }

    private IQueryNode ApplyModifier(IQueryNode node, Modifier mod)
    {
        // check if modifier is not already defined and is default
        if (!(node is ModifierQueryNode modNode))
        {
            return new ModifierQueryNode(node, mod);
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

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
