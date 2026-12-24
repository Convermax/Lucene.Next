using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Search;
using Lucene.Util;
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

public class RegexpQueryNode : QueryNodeImpl, TextableQueryNode, FieldableNode
{
    private ICharSequence text;
    private ICharSequence field;
    /// <summary>
    /// </summary>
    /// <param name = "field">- field name</param>
    /// <param name = "text">- value that contains a regular expression</param>
    /// <param name = "begin">- position in the query string</param>
    /// <param name = "end">- position in the query string</param>
    public RegexpQueryNode(ICharSequence field, ICharSequence text, int begin, int end)
    {
        this.field = field;
        this.text = text.SubSequence(begin, end);
    }

    /// <summary>
    /// </summary>
    /// <param name = "field">- field name</param>
    /// <param name = "text">- value that contains a regular expression</param>
    public RegexpQueryNode(ICharSequence field, ICharSequence text) : this(field, text, 0, text.length())
    {
    }

    public virtual BytesRef TextToBytesRef()
    {
        return new BytesRef(text);
    }

    public override string ToString()
    {
        return "<regexp field='" + this.field + "' term='" + this.text + "'/>";
    }

    public override RegexpQueryNode CloneTree()
    {
        RegexpQueryNode clone = (RegexpQueryNode)(base.CloneTree());
        clone.field = this.field;
        clone.text = this.text;
        return clone;
    }

    public virtual ICharSequence GetText()
    {
        return text;
    }

    public virtual void SetText(ICharSequence text)
    {
        this.text = text;
    }

    public virtual ICharSequence GetField()
    {
        return field;
    }

    public virtual string GetFieldAsString()
    {
        return field.ToString();
    }

    public virtual void SetField(ICharSequence field)
    {
        this.field = field;
    }

    public override ICharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        return IsDefaultField(field) ? "/" + text + "/" : field + ":/" + text + "/";
    }
}
