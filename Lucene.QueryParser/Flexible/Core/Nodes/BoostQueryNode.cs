using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Queryparser.Flexible.Messages;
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
public class BoostQueryNode : QueryNodeImpl
{
    private float value;
    /// <summary>
    /// Constructs a boost node
    /// </summary>
    /// <param name = "query">the query to be boosted</param>
    /// <param name = "value">the boost value, it may vary from 0.0 to 1.0</param>
    public BoostQueryNode(QueryNode query, float value)
    {
        if (query == null)
        {
            throw new QueryNodeError(new MessageImpl(QueryParserMessages.NODE_ACTION_NOT_SUPPORTED, "query", "null"));
        }

        this.value = value;
        SetLeaf(false);
        Allocate();
        Add(query);
    }

    /// <summary>
    /// Returns the single child which this node boosts.
    /// </summary>
    /// <returns>the single child which this node boosts</returns>
    public virtual QueryNode GetChild()
    {
        IList<QueryNode> children = GetChildren();
        if (children == null || children.Count == 0)
        {
            return null;
        }

        return children[0];
    }

    /// <summary>
    /// Returns the boost value. It may vary from 0.0 to 1.0.
    /// </summary>
    /// <returns>the boost value</returns>
    public virtual float GetValue()
    {
        return this.value;
    }

    /// <summary>
    /// Returns the boost value parsed to a string.
    /// </summary>
    /// <returns>the parsed value</returns>
    private CharSequence GetValueString()
    {
        float f = Float.ValueOf(this.value);
        if (f == f.LongValue())
            return "" + f.LongValue();
        else
            return "" + f;
    }

    public override string ToString()
    {
        return "<boost value='" + GetValueString() + "'>" + "\n" + GetChild().ToString() + "\n</boost>";
    }

    public override CharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChild() == null)
            return "";
        return GetChild().ToQueryString(escapeSyntaxParser) + "^" + GetValueString();
    }

    public override QueryNode CloneTree()
    {
        BoostQueryNode clone = (BoostQueryNode)(base.CloneTree());
        clone.value = this.value;
        return clone;
    }
}