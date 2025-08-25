using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Queryparser.Flexible.Core.Util;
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
public class AbstractRangeQueryNode<T> : QueryNodeImpl, RangeQueryNode<FieldValuePairQueryNode<object>>
{
    private bool lowerInclusive, upperInclusive;
    /// <summary>
    /// Constructs an {@link AbstractRangeQueryNode}, it should be invoked only by its extenders.
    /// </summary>
    protected AbstractRangeQueryNode()
    {
        SetLeaf(false);
        Allocate();
    }

    /// <summary>
    /// Returns the field associated with this node.
    /// </summary>
    /// <returns>the field associated with this node</returns>
    /// <remarks>@seeFieldableNode</remarks>
    public virtual CharSequence GetField()
    {
        CharSequence field = null;
        T lower = GetLowerBound();
        T upper = GetUpperBound();
        if (lower != null)
        {
            field = lower.GetField();
        }
        else if (upper != null)
        {
            field = upper.GetField();
        }

        return field;
    }

    /// <summary>
    /// Sets the field associated with this node.
    /// </summary>
    /// <param name = "fieldName">the field associated with this node</param>
    public virtual void SetField(CharSequence fieldName)
    {
        T lower = GetLowerBound();
        T upper = GetUpperBound();
        if (lower != null)
        {
            lower.SetField(fieldName);
        }

        if (upper != null)
        {
            upper.SetField(fieldName);
        }
    }

    /// <summary>
    /// Returns the lower bound node.
    /// </summary>
    /// <returns>the lower bound node.</returns>
    public virtual T GetLowerBound()
    {
        return (T)(GetChildren()[0]);
    }

    /// <summary>
    /// Returns the upper bound node.
    /// </summary>
    /// <returns>the upper bound node.</returns>
    public virtual T GetUpperBound()
    {
        return (T)(GetChildren()[1]);
    }

    /// <summary>
    /// Returns whether the lower bound is inclusive or exclusive.
    /// </summary>
    /// <returns><code>true</code> if the lower bound is inclusive, otherwise, <code>false</code></returns>
    public virtual bool IsLowerInclusive()
    {
        return lowerInclusive;
    }

    /// <summary>
    /// Returns whether the upper bound is inclusive or exclusive.
    /// </summary>
    /// <returns><code>true</code> if the upper bound is inclusive, otherwise, <code>false</code></returns>
    public virtual bool IsUpperInclusive()
    {
        return upperInclusive;
    }

    /// <summary>
    /// Sets the lower and upper bounds.
    /// </summary>
    /// <param name = "lower">the lower bound, <code>null</code> if lower bound is open</param>
    /// <param name = "upper">the upper bound, <code>null</code> if upper bound is open</param>
    /// <param name = "lowerInclusive"><code>true</code> if the lower bound is inclusive, otherwise, <code>false
    ///     </code></param>
    /// <param name = "upperInclusive"><code>true</code> if the upper bound is inclusive, otherwise, <code>false
    ///     </code></param>
    /// <remarks>
    /// @see#getLowerBound()
    /// @see#getUpperBound()
    /// @see#isLowerInclusive()
    /// @see#isUpperInclusive()
    /// </remarks>
    public virtual void SetBounds(T lower, T upper, bool lowerInclusive, bool upperInclusive)
    {
        if (lower != null && upper != null)
        {
            string lowerField = StringUtils.ToString(lower.GetField());
            string upperField = StringUtils.ToString(upper.GetField());
            if ((upperField != null || lowerField != null) && ((upperField != null && !upperField.Equals(lowerField)) || !lowerField.Equals(upperField)))
            {
                throw new ArgumentException("lower and upper bounds should have the same field name!");
            }

            this.lowerInclusive = lowerInclusive;
            this.upperInclusive = upperInclusive;
            List<QueryNode> children = new List(2);
            children.Add(lower);
            children.Add(upper);
            Set(children);
        }
    }

    public override CharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        StringBuilder sb = new StringBuilder();
        T lower = GetLowerBound();
        T upper = GetUpperBound();
        if (lowerInclusive)
        {
            sb.Append('[');
        }
        else
        {
            sb.Append('{');
        }

        if (lower != null)
        {
            sb.Append(lower.ToQueryString(escapeSyntaxParser));
        }
        else
        {
            sb.Append("...");
        }

        sb.Append(' ');
        if (upper != null)
        {
            sb.Append(upper.ToQueryString(escapeSyntaxParser));
        }
        else
        {
            sb.Append("...");
        }

        if (upperInclusive)
        {
            sb.Append(']');
        }
        else
        {
            sb.Append('}');
        }

        return sb.ToString();
    }

    public override string ToString()
    {
        StringBuilder sb = new StringBuilder("<").Append(GetType().GetCanonicalName());
        sb.Append(" lowerInclusive=").Append(IsLowerInclusive());
        sb.Append(" upperInclusive=").Append(IsUpperInclusive());
        sb.Append(">\n\t");
        sb.Append(GetUpperBound()).Append("\n\t");
        sb.Append(GetLowerBound()).Append("\n");
        sb.Append("</").Append(GetType().GetCanonicalName()).Append(">\n");
        return sb.ToString();
    }

    Lucene.Queryparser.Flexible.Core.Nodes.FieldValuePairQueryNode<object> Lucene.Queryparser.Flexible.Core.Nodes.RangeQueryNode<Lucene.Queryparser.Flexible.Core.Nodes.FieldValuePairQueryNode<object>>.GetLowerBound()
    {
        return GetLowerBound();
    }

    Lucene.Queryparser.Flexible.Core.Nodes.FieldValuePairQueryNode<object> Lucene.Queryparser.Flexible.Core.Nodes.RangeQueryNode<Lucene.Queryparser.Flexible.Core.Nodes.FieldValuePairQueryNode<object>>.GetUpperBound()
    {
        return GetUpperBound();
    }
}