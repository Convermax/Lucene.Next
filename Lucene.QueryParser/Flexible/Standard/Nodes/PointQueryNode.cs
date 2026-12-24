using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
using static Lucene.Queryparser.Flexible.Core.Parser.EscapeQuerySyntax;
using Lucene.Queryparser.Flexible.Standard.Config;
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

public class PointQueryNode : QueryNodeImpl, FieldValuePairQueryNode<Number>
{
    private NumberFormat numberFormat;
    private ICharSequence field;
    private Number value;
    /// <summary>
    /// Creates a {@link PointQueryNode} object using the given field, {@link Number} value and {@link
    /// NumberFormat} used to convert the value to {@link String}.
    /// </summary>
    /// <param name = "field">the field associated with this query node</param>
    /// <param name = "value">the value hold by this node</param>
    /// <param name = "numberFormat">the {@link NumberFormat} used to convert the value to {@link String}</param>
    public PointQueryNode(ICharSequence field, Number value, NumberFormat numberFormat) : base()
    {
        SetNumberFormat(numberFormat);
        SetField(field);
        SetValue(value);
    }

    /// <summary>
    /// Returns the field associated with this node.
    /// </summary>
    /// <returns>the field associated with this node</returns>
    public virtual ICharSequence GetField()
    {
        return this.field;
    }

    /// <summary>
    /// Sets the field associated with this node.
    /// </summary>
    /// <param name = "fieldName">the field associated with this node</param>
    public virtual void SetField(ICharSequence fieldName)
    {
        this.field = fieldName;
    }

    public virtual CharSequence GetTermEscaped(EscapeQuerySyntax escaper)
    {
        return escaper.Escape(numberFormat.Format(this.value), Locale.ROOT, Type.NORMAL);
    }

    public override ICharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        if (IsDefaultField(this.field))
        {
            return GetTermEscaped(escapeSyntaxParser);
        }
        else
        {
            return this.field + ":" + GetTermEscaped(escapeSyntaxParser);
        }
    }

    /// <summary>
    /// Sets the {@link NumberFormat} used to convert the value to {@link String}.
    /// </summary>
    /// <param name = "format">the {@link NumberFormat} used to convert the value to {@link String}</param>
    public virtual void SetNumberFormat(NumberFormat format)
    {
        this.numberFormat = format;
    }

    /// <summary>
    /// Returns the {@link NumberFormat} used to convert the value to {@link String}.
    /// </summary>
    /// <returns>the {@link NumberFormat} used to convert the value to {@link String}</returns>
    public virtual NumberFormat GetNumberFormat()
    {
        return this.numberFormat;
    }

    /// <summary>
    /// Returns the numeric value as {@link Number}.
    /// </summary>
    /// <returns>the numeric value</returns>
    public virtual Number GetValue()
    {
        return value;
    }

    /// <summary>
    /// Sets the numeric value.
    /// </summary>
    /// <param name = "value">the numeric value</param>
    public override void SetValue(Number value)
    {
        this.value = value;
    }

    public override string ToString()
    {
        return "<numeric field='" + this.field + "' number='" + numberFormat.Format(value) + "'/>";
    }
}
