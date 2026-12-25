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
/// A <see cref="FieldQueryNode"/> represents a element that contains field/text tuple
/// </summary>
public class FieldQueryNode : QueryNodeImpl, IFieldValuePairQueryNode<ICharSequence>, ITextableQueryNode
{
    /// <summary>
    /// The term's field
    /// </summary>
    protected ICharSequence field;
    /// <summary>
    /// The term's text.
    /// </summary>
    protected ICharSequence text;
    /// <summary>
    /// The term's begin position.
    /// </summary>
    protected int begin;
    /// <summary>
    /// The term's end position.
    /// </summary>
    protected int end;
    /// <summary>
    /// The term's position increment.
    /// </summary>
    protected int positionIncrement;
    /// <summary>
    /// </summary>
    /// <param name = "field">- field name</param>
    /// <param name = "text">- value</param>
    /// <param name = "begin">- position in the query string</param>
    /// <param name = "end">- position in the query string</param>
    public FieldQueryNode(ICharSequence field, ICharSequence text, int begin, int end)
    {
        this.field = field;
        this.text = text;
        this.begin = begin;
        this.end = end;
        this.IsLeaf = true;
    }

    public virtual CharSequence GetTermEscaped(IEscapeQuerySyntax escaper)
    {
        return escaper.Escape(this.text, Locale.Default, IEscapeQuerySyntax.Type.Normal);
    }

    protected virtual ICharSequence GetTermEscapeQuoted(IEscapeQuerySyntax escaper)
    {
        return escaper.Escape(this.text, Locale.Default, IEscapeQuerySyntax.Type.String);
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escaper)
    {
        if (IsDefaultField(this.field))
        {
            return GetTermEscaped(escaper);
        }
        else
        {
            return this.field + ":" + GetTermEscaped(escaper);
        }
    }

    public override string ToString()
    {
        return "<field start='" + this.begin + "' end='" + this.end + "' field='" + this.field + "' text='" + this.text + "'/>";
    }

    /// <summary>
    /// </summary>
    /// <returns>the term</returns>
    public virtual string TextAsString
    {
        get
        {
            if (this.text == null)
                return null;
            else
                return this.text.ToString();
        }
    }

    /// <summary>
    /// returns null if the field was not specified in the query string
    /// </summary>
    /// <returns>the field</returns>
    public virtual string FieldAsString
    {
        get
        {
            if (this.field == null)
                return null;
            else
                return this.field.ToString();
        }
    }

    public virtual int Begin
    {
        get => this.begin;
        set => this.begin = value;
    }

    public virtual int End
    {
        get => this.end;
        set => this.end = value;
    }

    public virtual ICharSequence Field => this.field;

    public virtual void SetField(ICharSequence field)
    {
        this.field = field;
    }

    public virtual int PositionIncrement
    {
        get => this.positionIncrement;
        set => this.positionIncrement = value;
    }

    /// <param name = "text">the text to set</param>
    public virtual ICharSequence Text
    {
        get => this.text;
        set => this.text = value;
    }

    public override FieldQueryNode CloneTree()
    {
        FieldQueryNode fqn = (FieldQueryNode)(base.CloneTree());
        fqn.begin = this.begin;
        fqn.end = this.end;
        fqn.field = this.field;
        fqn.text = this.text;
        fqn.positionIncrement = this.positionIncrement;
        fqn.toQueryStringIgnoreFields = this.toQueryStringIgnoreFields;
        return fqn;
    }

    public virtual ICharSequence Value => Text;

    public virtual void SetValue(ICharSequence value)
    {
        Text = value;
    }
}
