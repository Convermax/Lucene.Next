using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor converts every <see cref="WildcardQueryNode"/> that is "*:*" to <see cref="MatchAllDocsQueryNode"/>.
/// </summary>
/// <seealso cref="MatchAllDocsQueryNode"/>
/// <seealso cref="MatchAllDocsQuery"/>
public class MatchAllDocsQueryNodeProcessor : QueryNodeProcessorImpl
{
    public MatchAllDocsQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is FieldQueryNode fqn)
        {
            if (fqn.Field.ToString().Equals("*", StringComparison.Ordinal) && fqn.Text.ToString().Equals("*", StringComparison.Ordinal))
            {
                return new MatchAllDocsQueryNode();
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
