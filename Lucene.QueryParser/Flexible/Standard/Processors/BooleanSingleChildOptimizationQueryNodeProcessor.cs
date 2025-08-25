using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
using static Lucene.Queryparser.Flexible.Core.Nodes.ModifierQueryNode;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Standard.Nodes;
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
public class BooleanSingleChildOptimizationQueryNodeProcessor : QueryNodeProcessorImpl
{
    public BooleanSingleChildOptimizationQueryNodeProcessor()
    {
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is BooleanQueryNode)
        {
            IList<QueryNode> children = node.GetChildren();
            if (children != null && children.Count == 1)
            {
                QueryNode child = children[0];
                if (child is ModifierQueryNode)
                {
                    ModifierQueryNode modNode = (ModifierQueryNode)(child);
                    if (modNode is BooleanModifierNode || modNode.GetModifier() == Modifier.MOD_NONE)
                    {
                        return child;
                    }
                }
                else
                {
                    return child;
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