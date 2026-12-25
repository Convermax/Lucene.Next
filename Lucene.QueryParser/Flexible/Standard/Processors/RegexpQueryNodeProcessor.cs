using Lucene.Analysis;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// Processor for Regexp queries.
/// </summary>
public class RegexpQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is RegexpQueryNode regexpNode)
        {
            Analyzer analyzer = QueryConfigHandler.Get(ConfigurationKeys.Analyzer);
            if (analyzer != null)
            {
                string text = regexpNode.Text.ToString();
                // because we call utf8ToString, this will only work with the default
                // TermToBytesRefAttribute
                text = analyzer.Normalize(regexpNode.FieldAsString, text).Utf8ToString();
                regexpNode.Text = CharBuffer.Wrap(text);
            }
        }

        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
