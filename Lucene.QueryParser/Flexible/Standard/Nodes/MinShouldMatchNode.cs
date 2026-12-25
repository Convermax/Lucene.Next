using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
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
/// Node that represents a minimum-should-match restriction on a <see cref="GroupQueryNode"/>.
/// </summary>
public class MinShouldMatchNode : QueryNodeImpl
{
    public readonly int minShouldMatch;
    public readonly GroupQueryNode groupQueryNode;
    public MinShouldMatchNode(int minShouldMatch, GroupQueryNode groupQueryNode)
    {
        this.minShouldMatch = minShouldMatch;
        this.groupQueryNode = groupQueryNode;
        this.SetLeaf(false);
        this.Allocate();
        Add(groupQueryNode);
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        return groupQueryNode.ToQueryString(escapeSyntaxParser) + "@" + minShouldMatch;
    }
}
