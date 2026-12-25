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
/// A <see cref="NoTokenFoundQueryNode"/> is used if a term is convert into no tokens by the
/// tokenizer/lemmatizer/analyzer (null).
/// </summary>
public class NoTokenFoundQueryNode : DeletedQueryNode
{
    public NoTokenFoundQueryNode() : base()
    {
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escaper)
    {
        return "[NTF]";
    }

    public override string ToString()
    {
        return "<notokenfound/>";
    }

    public override IQueryNode CloneTree()
    {
        NoTokenFoundQueryNode clone = (NoTokenFoundQueryNode)(base.CloneTree());
        return clone;
    }
}
