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
public class OpaqueQueryNode : QueryNodeImpl
{
    private CharSequence schema;
    private CharSequence value;
    /// <summary>
    /// </summary>
    /// <param name = "schema">- schema identifier</param>
    /// <param name = "value">- value that was not parsed</param>
    public OpaqueQueryNode(CharSequence schema, CharSequence value)
    {
        this.SetLeaf(true);
        this.schema = schema;
        this.value = value;
    }

    public override string ToString()
    {
        return "<opaque schema='" + this.schema + "' value='" + this.value + "'/>";
    }

    public override CharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        return "@" + this.schema + ":'" + this.value + "'";
    }

    public override QueryNode CloneTree()
    {
        OpaqueQueryNode clone = (OpaqueQueryNode)(base.CloneTree());
        clone.schema = this.schema;
        clone.value = this.value;
        return clone;
    }

    /// <summary>
    /// </summary>
    /// <returns>the schema</returns>
    public virtual CharSequence GetSchema()
    {
        return this.schema;
    }

    /// <summary>
    /// </summary>
    /// <returns>the value</returns>
    public virtual CharSequence GetValue()
    {
        return this.value;
    }
}