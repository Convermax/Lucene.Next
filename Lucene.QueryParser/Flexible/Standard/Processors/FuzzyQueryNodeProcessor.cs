using Lucene.Analysis;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Standard.Config;
using Lucene.Search;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor iterates the query node tree looking for every <see cref="FuzzyQueryNode"/>, when this
/// kind of node is found, it checks on the query configuration for <c>ConfigurationKeys.FuzzyConfig</c>, gets the fuzzy prefix length and default similarity from it and
/// set to the fuzzy node. For more information about fuzzy prefix length check: <see cref="FuzzyQuery"/>.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.FuzzyConfig</c></remarks>
/// <seealso cref="FuzzyQuery"/>
/// <seealso cref="FuzzyQueryNode"/>
public class FuzzyQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        return node;
    }

    protected override IQueryNode PreProcessNode(IQueryNode node)
    {
        if (node is FuzzyQueryNode fuzzyNode)
        {
            QueryConfigHandler config = QueryConfigHandler;
            Analyzer analyzer = QueryConfigHandler.Get(ConfigurationKeys.Analyzer);
            if (analyzer != null)
            {
                // because we call utf8ToString, this will only work with the default
                // TermToBytesRefAttribute
                string text = fuzzyNode.TextAsString;
                text = analyzer.Normalize(fuzzyNode.FieldAsString, text).Utf8ToString();
                fuzzyNode.Text = CharBuffer.Wrap(text);
            }

            FuzzyConfig fuzzyConfig = null;
            if ((fuzzyConfig = config.Get(ConfigurationKeys.FuzzyConfig)) != null)
            {
                fuzzyNode.PrefixLength = fuzzyConfig.PrefixLength;
                if (fuzzyNode.Similarity < 0)
                {
                    fuzzyNode.Similarity = fuzzyConfig.MinSimilarity;
                }
            }
            else if (fuzzyNode.Similarity < 0)
            {
                throw new ArgumentException("No FUZZY_CONFIG set in the config");
            }
        }

        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
