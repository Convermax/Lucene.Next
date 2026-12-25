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
/// A <see cref="OpaqueQueryNode"/> is used for specify values that are not supposed to be parsed by the
/// parser. For example: and XPATH query in the middle of a query string a
/// b @xpath:'/bookstore/book[1]/title' c d
/// </summary>
public class OpaqueQueryNode : QueryNodeImpl
{
    private ICharSequence schema;
    private ICharSequence value;
    /// <summary>
    /// </summary>
    /// <param name = "schema">- schema identifier</param>
    /// <param name = "value">- value that was not parsed</param>
    public OpaqueQueryNode(ICharSequence schema, ICharSequence value)
    {
        this.SetLeaf(true);
        this.schema = schema;
        this.value = value;
    }

    public override string ToString()
    {
        return "<opaque schema='" + this.schema + "' value='" + this.value + "'/>";
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        return "@" + this.schema + ":'" + this.value + "'";
    }

    public override IQueryNode CloneTree()
    {
        OpaqueQueryNode clone = (OpaqueQueryNode)(base.CloneTree());
        clone.schema = this.schema;
        clone.value = this.value;
        return clone;
    }

    /// <summary>
    /// </summary>
    /// <returns>the schema</returns>
    public virtual ICharSequence GetSchema()
    {
        return this.schema;
    }

    /// <summary>
    /// </summary>
    /// <returns>the value</returns>
    public virtual ICharSequence GetValue()
    {
        return this.value;
    }
}
