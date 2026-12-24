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

namespace Lucene.Queryparser.Flexible.Core.Nodes;

public class NoTokenFoundQueryNode : DeletedQueryNode
{
    public NoTokenFoundQueryNode() : base()
    {
    }

    public override ICharSequence ToQueryString(EscapeQuerySyntax escaper)
    {
        return "[NTF]";
    }

    public override string ToString()
    {
        return "<notokenfound/>";
    }

    public override QueryNode CloneTree()
    {
        NoTokenFoundQueryNode clone = (NoTokenFoundQueryNode)(base.CloneTree());
        return clone;
    }
}
