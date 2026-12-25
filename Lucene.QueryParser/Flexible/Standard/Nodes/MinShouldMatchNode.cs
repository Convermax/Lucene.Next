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
    public readonly int MinShouldMatch;
    public readonly GroupQueryNode GroupQueryNode;
    public MinShouldMatchNode(int minShouldMatch, GroupQueryNode groupQueryNode)
    {
        this.MinShouldMatch = minShouldMatch;
        this.GroupQueryNode = groupQueryNode;
        this.IsLeaf = false;
        this.Allocate();
        Add(groupQueryNode);
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        return GroupQueryNode.ToQueryString(escapeSyntaxParser) + "@" + MinShouldMatch;
    }
}
