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
    public static readonly string OPEN_RANGE_TOKEN = "*";
    public OpenRangeQueryNodeProcessor()
    {
    }

    protected override IQueryNode PostProcessNode(IQueryNode node)
    {
        if (node is TermRangeQueryNode rangeNode)
        {
            FieldQueryNode lowerNode = rangeNode.GetLowerBound();
            FieldQueryNode upperNode = rangeNode.GetUpperBound();
            ICharSequence lowerText = lowerNode.GetText();
            ICharSequence upperText = upperNode.GetText();
            if (OPEN_RANGE_TOKEN.Equals(upperNode.GetTextAsString()) && (!(upperText is UnescapedCharSequence) || !((UnescapedCharSequence)(upperText)).WasEscaped(0)))
            {
                upperText = "";
            }

            if (OPEN_RANGE_TOKEN.Equals(lowerNode.GetTextAsString()) && (!(lowerText is UnescapedCharSequence) || !((UnescapedCharSequence)(lowerText)).WasEscaped(0)))
            {
                lowerText = "";
            }

            lowerNode.SetText(lowerText);
            upperNode.SetText(upperText);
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
