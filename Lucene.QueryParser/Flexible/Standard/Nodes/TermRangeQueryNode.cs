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

namespace Lucene.Queryparser.Flexible.Standard.Nodes;

public class TermRangeQueryNode : AbstractRangeQueryNode<FieldQueryNode>
{
    /// <summary>
    /// Constructs a {@link TermRangeQueryNode} object using the given {@link FieldQueryNode} as its
    /// bounds.
    /// </summary>
    /// <param name = "lower">the lower bound</param>
    /// <param name = "upper">the upper bound</param>
    /// <param name = "lowerInclusive"><code>true</code> if the lower bound is inclusive, otherwise, <code>false
    ///     </code></param>
    /// <param name = "upperInclusive"><code>true</code> if the upper bound is inclusive, otherwise, <code>false
    ///     </code></param>
    public TermRangeQueryNode(FieldQueryNode lower, FieldQueryNode upper, bool lowerInclusive, bool upperInclusive)
    {
        SetBounds(lower, upper, lowerInclusive, upperInclusive);
    }
}
