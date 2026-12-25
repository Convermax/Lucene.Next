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

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="MatchAllDocsQueryNode"/> indicates that a query node tree or subtree will match all
/// documents if executed in the index.
/// </summary>
public class MatchAllDocsQueryNode : QueryNodeImpl
{
    public MatchAllDocsQueryNode()
    {
    }

    public override string ToString()
    {
        return "<matchAllDocs field='*' term='*'/>";
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        return "*:*";
    }

    public override MatchAllDocsQueryNode CloneTree()
    {
        MatchAllDocsQueryNode clone = (MatchAllDocsQueryNode)(base.CloneTree());
        return clone;
    }
}
