using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Queryparser.Flexible.Core.Processors;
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
public class DeletedQueryNode : QueryNodeImpl
{
    public DeletedQueryNode()
    {
    }

    public override CharSequence ToQueryString(EscapeQuerySyntax escaper)
    {
        return "[DELETEDCHILD]";
    }

    public override string ToString()
    {
        return "<deleted/>";
    }

    public override QueryNode CloneTree()
    {
        DeletedQueryNode clone = (DeletedQueryNode)(base.CloneTree());
        return clone;
    }
}