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

public class WildcardQueryNode : FieldQueryNode
{
    /// <summary>
    /// </summary>
    /// <param name = "field">- field name</param>
    /// <param name = "text">- value that contains one or more wild card characters (? or *)</param>
    /// <param name = "begin">- position in the query string</param>
    /// <param name = "end">- position in the query string</param>
    public WildcardQueryNode(ICharSequence field, ICharSequence text, int begin, int end) : base(field, text, begin, end)
    {
    }

    public WildcardQueryNode(FieldQueryNode fqn) : this(fqn.GetField(), fqn.GetText(), fqn.GetBegin(), fqn.GetEnd())
    {
    }

    public override ICharSequence ToQueryString(EscapeQuerySyntax escaper)
    {
        if (IsDefaultField(this.field))
        {
            return this.text;
        }
        else
        {
            return this.field + ":" + this.text;
        }
    }

    public override string ToString()
    {
        return "<wildcard field='" + this.field + "' term='" + this.text + "'/>";
    }

    public override WildcardQueryNode CloneTree()
    {
        WildcardQueryNode clone = (WildcardQueryNode)(base.CloneTree());
        return clone;
    }
}
