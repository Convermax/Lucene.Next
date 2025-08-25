using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Processors;
using Lucene.Queryparser.Flexible.Core.Util;
using Lucene.Queryparser.Flexible.Standard.Nodes;
// javadocs
using Lucene.Search;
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
public class OpenRangeQueryNodeProcessor : QueryNodeProcessorImpl
{
    public static readonly string OPEN_RANGE_TOKEN = "*";
    public OpenRangeQueryNodeProcessor()
    {
    }

    protected override QueryNode PostProcessNode(QueryNode node)
    {
        if (node is TermRangeQueryNode)
        {
            TermRangeQueryNode rangeNode = (TermRangeQueryNode)(node);
            FieldQueryNode lowerNode = rangeNode.GetLowerBound();
            FieldQueryNode upperNode = rangeNode.GetUpperBound();
            CharSequence lowerText = lowerNode.GetText();
            CharSequence upperText = upperNode.GetText();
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

    protected override QueryNode PreProcessNode(QueryNode node)
    {
        return node;
    }

    protected override IList<QueryNode> SetChildrenOrder(IList<QueryNode> children)
    {
        return children;
    }
}