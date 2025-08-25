using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Core.Util;
using static Lucene.Queryparser.Flexible.Standard.Config.StandardQueryConfigHandler;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Flexible.Standard.Processors;
public class BoostQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is FieldableNode && (node.GetParent() == null || !(node.GetParent() is FieldableNode)))
        {
            FieldableNode fieldNode = (FieldableNode)(node);
            QueryConfigHandler config = GetQueryConfigHandler();
            if (config != null)
            {
                CharSequence field = fieldNode.GetField();
                FieldConfig fieldConfig = config.GetFieldConfig(StringUtils.ToString(field));
                if (fieldConfig != null)
                {
                    float boost = fieldConfig[ConfigurationKeys.BOOST];
                    if (boost != null)
                    {
                        return new BoostQueryNode(node, boost);
                    }
                }
            }
        }

        return node;
    }

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}