using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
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

namespace Lucene.Queryparser.Flexible.Spans;
public class UniqueFieldQueryNodeProcessor : QueryNodeProcessorImpl
{
    protected override QueryNode PostProcessNode(QueryNode node)
    {
        return node;
    }

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        if (node is FieldableNode)
        {
            FieldableNode fieldNode = (FieldableNode)(node);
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

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}