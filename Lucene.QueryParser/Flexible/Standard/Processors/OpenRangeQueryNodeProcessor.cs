using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Processors;
using Lucene.QueryParsers.Flexible.Core.Util;
using Lucene.QueryParsers.Flexible.Standard.Nodes;
// javadocs
using Lucene.Search;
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
/// Processes <see cref="TermRangeQuery"/>s with open ranges.
/// </summary>
public class OpenRangeQueryNodeProcessor : QueryNodeProcessorImpl
{
    public static readonly string OpenRangeToken = "*";
    public OpenRangeQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is TermRangeQueryNode rangeNode)
        {
            FieldQueryNode lowerNode = rangeNode.LowerBound;
            FieldQueryNode upperNode = rangeNode.UpperBound;
            ICharSequence lowerText = lowerNode.Text;
            ICharSequence upperText = upperNode.Text;
            if (OpenRangeToken.Equals(upperNode.TextAsString) && (!(upperText is UnescapedCharSequence) || !((UnescapedCharSequence)(upperText)).WasEscaped(0)))
            {
                upperText = "";
            }

            if (OpenRangeToken.Equals(lowerNode.TextAsString) && (!(lowerText is UnescapedCharSequence) || !((UnescapedCharSequence)(lowerText)).WasEscaped(0)))
            {
                lowerText = "";
            }

            lowerNode.Text = lowerText;
            upperNode.Text = upperText;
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
