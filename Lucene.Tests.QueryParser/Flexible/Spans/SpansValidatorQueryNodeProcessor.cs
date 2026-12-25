using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Messages;

namespace Lucene.QueryParsers.Flexible.Spans;

public class SpansValidatorQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        if (!((node is BooleanQueryNode && !(node is AndQueryNode)) || node.GetType() == typeof(FieldQueryNode)))
        {
            throw new QueryNodeException(new MessageImpl(QueryParserMessages.NodeActionNotSupported));
        }

        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
