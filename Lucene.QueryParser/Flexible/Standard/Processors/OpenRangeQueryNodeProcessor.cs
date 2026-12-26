using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// Processes <see cref="TermRangeQuery"/>s with open ranges.
/// </summary>
public class OpenRangeQueryNodeProcessor : QueryNodeProcessorImpl
{
    public static readonly string OpenRangeToken = "*";

    public OpenRangeQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is TermRangeQueryNode rangeNode)
        {
            FieldQueryNode lowerNode = rangeNode.LowerBound;
            FieldQueryNode upperNode = rangeNode.UpperBound;
            if (OpenRangeToken.Equals(upperNode.TextAsString, StringComparison.Ordinal) && !upperNode.WasEscaped(0))
            {
                upperNode.Text = "";
            }

            if (OpenRangeToken.Equals(lowerNode.TextAsString, StringComparison.Ordinal) && !lowerNode.WasEscaped(0))
            {
                lowerNode.Text = "";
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
