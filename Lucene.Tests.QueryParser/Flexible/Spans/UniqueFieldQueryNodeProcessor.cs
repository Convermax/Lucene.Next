using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;

namespace Lucene.QueryParsers.Flexible.Spans;

public class UniqueFieldQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        if (node is IFieldableNode fieldNode)
        {
            QueryConfigHandler queryConfig = QueryConfigHandler;
            if (queryConfig == null)
            {
                throw new ArgumentException("A config handler is expected by the processor UniqueFieldQueryNodeProcessor!");
            }

            if (!queryConfig.Has(SpansQueryConfigHandler.UniqueField))
            {
                throw new ArgumentException("UniqueFieldAttribute should be defined in the config handler!");
            }

            string uniqueField = queryConfig.Get(SpansQueryConfigHandler.UniqueField);
            fieldNode.SetField(CharBuffer.Wrap(uniqueField));
        }

        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
