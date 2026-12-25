using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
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
            QueryConfigHandler queryConfig = GetQueryConfigHandler();
            if (queryConfig == null)
            {
                throw new ArgumentException("A config handler is expected by the processor UniqueFieldQueryNodeProcessor!");
            }

            if (!queryConfig.Has(SpansQueryConfigHandler.UNIQUE_FIELD))
            {
                throw new ArgumentException("UniqueFieldAttribute should be defined in the config handler!");
            }

            string uniqueField = queryConfig[SpansQueryConfigHandler.UNIQUE_FIELD];
            fieldNode.SetField(uniqueField);
        }

        return node;
    }

    protected override IList<IQueryNode> SetChildrenOrder(IList<IQueryNode> children)
    {
        return children;
    }
}
