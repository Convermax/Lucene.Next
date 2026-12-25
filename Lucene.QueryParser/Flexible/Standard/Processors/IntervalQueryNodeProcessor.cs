using Lucene.Analysis;
using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Messages;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor makes sure that <c>ConfigurationKeys.Analyzer</c> is defined in the <see cref="QueryConfigHandler"/> and injects this analyzer into <see cref="IntervalQueryNode"/>s.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.Analyzer</c></remarks>
public class IntervalQueryNodeProcessor : QueryNodeProcessorImpl
{
    private Analyzer analyzer;

    public override IQueryNode Process(IQueryNode queryTree)
    {
        this.analyzer = QueryConfigHandler.Get(ConfigurationKeys.Analyzer);
        return base.Process(queryTree);
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        if (node is IntervalQueryNode intervalQueryNode)
        {
            if (this.analyzer == null)
            {
                throw new QueryNodeException(new MessageImpl(QueryParserMessages.AnalyzerRequired, intervalQueryNode.ToString()));
            }

            intervalQueryNode.SetAnalyzer(this.analyzer);
        }

        return node;
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
