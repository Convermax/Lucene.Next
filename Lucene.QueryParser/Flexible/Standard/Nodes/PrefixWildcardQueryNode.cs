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

public class PrefixWildcardQueryNode : WildcardQueryNode
{
    /// <summary>
    /// </summary>
    /// <param name = "field">- field name</param>
    /// <param name = "text">- value including the wildcard</param>
    /// <param name = "begin">- position in the query string</param>
    /// <param name = "end">- position in the query string</param>
    public PrefixWildcardQueryNode(ICharSequence field, ICharSequence text, int begin, int end) : base(field, text, begin, end)
    {
    }

    public PrefixWildcardQueryNode(FieldQueryNode fqn) : this(fqn.GetField(), fqn.GetText(), fqn.GetBegin(), fqn.GetEnd())
    {
    }

    public override string ToString()
    {
        return "<prefixWildcard field='" + this.field + "' term='" + this.text + "'/>";
    }

    public override PrefixWildcardQueryNode CloneTree()
    {
        PrefixWildcardQueryNode clone = (PrefixWildcardQueryNode)(base.CloneTree());
        return clone;
    }
}
