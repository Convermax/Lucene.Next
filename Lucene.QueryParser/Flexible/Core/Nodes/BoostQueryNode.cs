using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Messages;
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
/// <para>
/// A <see cref="BoostQueryNode"/> boosts the QueryNode tree which is under this node. So, it must only and
/// always have one child.
/// </para>
/// <para>
/// The boost value may vary from 0.0 to 1.0.
/// </para>
/// </summary>
public class BoostQueryNode : QueryNodeImpl
{
    private float value;
    /// <summary>
    /// Constructs a boost node
    /// </summary>
    /// <param name = "query">the query to be boosted</param>
    /// <param name = "value">the boost value, it may vary from 0.0 to 1.0</param>
    public BoostQueryNode(IQueryNode query, float value)
    {
        if (query == null)
        {
            throw new QueryNodeError(new MessageImpl(QueryParserMessages.NodeActionNotSupported, "query", "null"));
        }

        this.value = value;
        IsLeaf = false;
        Allocate();
        Add(query);
    }

    /// <summary>
    /// </summary>
    /// <returns>the single child which this node boosts</returns>
    public virtual IQueryNode Child
    {
        get
        {
            IList<IQueryNode> children = GetChildren();
            if (children == null || children.IsEmpty())
            {
                return null;
            }

            return children[0];
        }
    }

    /// <summary>
    /// Returns the boost value. It may vary from 0.0 to 1.0.
    /// </summary>
    /// <returns>the boost value</returns>
    public virtual float Value => this.value;

    /// <summary>
    /// Returns the boost value parsed to a string.
    /// </summary>
    /// <returns>the parsed value</returns>
    private ICharSequence GetValueString()
    {
        float f = Float.ValueOf(this.value);
        if (f == f.LongValue())
            return "" + f.LongValue();
        else
            return "" + f;
    }

    public override string ToString()
    {
        return "<boost value='" + GetValueString() + "'>" + "\n" + Child.ToString() + "\n</boost>";
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        if (Child == null)
            return "";
        return Child.ToQueryString(escapeSyntaxParser) + "^" + GetValueString();
    }

    public override IQueryNode CloneTree()
    {
        BoostQueryNode clone = (BoostQueryNode)(base.CloneTree());
        clone.value = this.value;
        return clone;
    }
}
