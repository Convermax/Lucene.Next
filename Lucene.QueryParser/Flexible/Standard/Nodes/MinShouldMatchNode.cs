using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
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

    public override ICharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        return groupQueryNode.ToQueryString(escapeSyntaxParser) + "@" + minShouldMatch;
    }
}
