using Lucene.QueryParsers.Flexible.Core.Nodes;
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

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// This query node represents a range query composed by <see cref="FieldQueryNode"/> bounds, which means
/// the bound values are strings.
/// </summary>
/// <seealso cref="FieldQueryNode"/>
/// <seealso cref="AbstractRangeQueryNode{T}"/>
public class TermRangeQueryNode : AbstractRangeQueryNode<FieldQueryNode>
{
    /// <summary>
    /// Constructs a <see cref="TermRangeQueryNode"/> object using the given <see cref="FieldQueryNode"/> as its
    /// bounds.
    /// </summary>
    /// <param name="lower">the lower bound</param>
    /// <param name="upper">the upper bound</param>
    /// <param name="lowerInclusive"><c>true</c> if the lower bound is inclusive, otherwise, <c>false</c></param>
    /// <param name="upperInclusive"><c>true</c> if the upper bound is inclusive, otherwise, <c>false</c></param>
    public TermRangeQueryNode(FieldQueryNode lower, FieldQueryNode upper, bool lowerInclusive, bool upperInclusive)
    {
        SetBounds(lower, upper, lowerInclusive, upperInclusive);
    }
}
