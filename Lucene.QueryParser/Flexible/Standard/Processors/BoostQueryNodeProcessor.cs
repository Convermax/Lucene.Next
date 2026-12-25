using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Core.Util;
using static Lucene.QueryParsers.Flexible.Standard.Config.StandardQueryConfigHandler;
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

namespace Lucene.QueryParsers.Flexible.Standard.Processors;

/// <summary>
/// This processor iterates the query node tree looking for every <see cref="IFieldableNode"/> that has
/// <c>ConfigurationKeys.BOOST</c> in its config. If there is, the boost is applied to that <see cref="IFieldableNode"/>.
/// </summary>
/// <remarks>See <c>ConfigurationKeys.BOOST</c></remarks>
/// <seealso cref="QueryConfigHandler"/>
/// <seealso cref="IFieldableNode"/>
public class BoostQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is IFieldableNode fieldNode && (node.GetParent() == null || !(node.GetParent() is IFieldableNode)))
        {
            QueryConfigHandler config = GetQueryConfigHandler();
            if (config != null)
            {
                ICharSequence field = fieldNode.GetField();
                FieldConfig fieldConfig = config.GetFieldConfig(StringUtils.ToString(field));
                if (fieldConfig != null)
                {
                    float boost = fieldConfig[ConfigurationKeys.Boost];
                    if (boost != null)
                    {
                        return new BoostQueryNode(node, boost);
                    }
                }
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
