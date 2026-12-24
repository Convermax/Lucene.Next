using Lucene.QueryParsers.Flexible.Core.Nodes;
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
/// A <see cref="PrefixWildcardQueryNode"/> represents wildcardquery that matches abc* or *. This does not
/// apply to phrases, this is a special case on the original lucene parser. TODO: refactor the code
/// to remove this special case from the parser. and probably do it on a Processor
/// </summary>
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
