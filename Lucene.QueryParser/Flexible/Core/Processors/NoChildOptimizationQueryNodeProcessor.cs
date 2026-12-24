using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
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

namespace Lucene.Queryparser.Flexible.Core.Processors;

public class NoChildOptimizationQueryNodeProcessor : QueryNodeProcessorImpl
{
    public NoChildOptimizationQueryNodeProcessor()
    {
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is BooleanQueryNode || node is BoostQueryNode || node is TokenizedPhraseQueryNode || node is ModifierQueryNode)
        {
            IList<QueryNode> children = node.GetChildren();
            if (children != null && children.Count > 0)
            {
                foreach (QueryNode child in children)
                {
                    if (!(child is DeletedQueryNode))
                    {
                        return node;
                    }
                }
            }

            return new MatchNoDocsQueryNode();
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
