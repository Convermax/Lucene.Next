using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using static Lucene.QueryParsers.Flexible.Core.Parser.IEscapeQuerySyntax;
using Lucene.QueryParsers.Flexible.Standard.Config;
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
/// This query node represents a field query that holds a point value. It is similar to <see cref="FieldQueryNode"/>, however the <c>GetValue()</c> returns a <see cref="Number"/>.
/// </summary>
/// <seealso cref="PointsConfig"/>
public class PointQueryNode : QueryNodeImpl, IFieldValuePairQueryNode<Number>
{
    private NumberFormat numberFormat;
    private ICharSequence field;
    private Number value;
    /// <summary>
    /// Creates a <see cref="Lucene.QueryParsers.Flexible.Standard.Nodes.PointQueryNode"/> object using the given field, <see cref="Number"/> value and <see cref="NumberFormat"/> used to convert the value to <see cref="string"/>.
    /// </summary>
    /// <param name="field">the field associated with this query node</param>
    /// <param name="value">the value hold by this node</param>
    /// <param name="numberFormat">the <see cref="NumberFormat"/> used to convert the value to <see cref="string"/></param>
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

    public virtual CharSequence GetTermEscaped(IEscapeQuerySyntax escaper)
    {
        return escaper.Escape(numberFormat.Format(this.value), Locale.ROOT, Type.NORMAL);
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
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
    /// Sets the <see cref="NumberFormat"/> used to convert the value to <see cref="string"/>.
    /// </summary>
    /// <param name="format">the <see cref="NumberFormat"/> used to convert the value to <see cref="string"/></param>
    public virtual void SetNumberFormat(NumberFormat format)
    {
        this.numberFormat = format;
    }

    /// <summary>
    /// Returns the <see cref="NumberFormat"/> used to convert the value to <see cref="string"/>.
    /// </summary>
    /// <returns>the <see cref="NumberFormat"/> used to convert the value to <see cref="string"/></returns>
    public virtual NumberFormat GetNumberFormat()
    {
        return this.numberFormat;
    }

    /// <summary>
    /// Returns the numeric value as <see cref="Number"/>.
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
