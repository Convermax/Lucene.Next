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

public class MatchAllDocsQueryNode : QueryNodeImpl
{
    public MatchAllDocsQueryNode()
    {
    }

    public override string ToString()
    {
        return "<matchAllDocs field='*' term='*'/>";
    }

    public override ICharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        return "*:*";
    }

    public override MatchAllDocsQueryNode CloneTree()
    {
        MatchAllDocsQueryNode clone = (MatchAllDocsQueryNode)(base.CloneTree());
        return clone;
    }
}
