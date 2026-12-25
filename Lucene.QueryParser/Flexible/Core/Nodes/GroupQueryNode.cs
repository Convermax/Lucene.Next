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
/// A <see cref="GroupQueryNode"/> represents a location where the original user typed real parenthesis on
/// the query string. This class is useful for queries like: a) a AND b OR c b) ( a AND b) OR c
/// </para>
/// <para>
/// Parenthesis might be used to define the boolean operation precedence.
/// </para>
/// </summary>
public class GroupQueryNode : QueryNodeImpl
{
    /// <summary>
    /// This QueryNode is used to identify parenthesis on the original query string
    /// </summary>
    public GroupQueryNode(IQueryNode query)
    {
        if (query == null)
        {
            throw new QueryNodeError(new MessageImpl(QueryParserMessages.PARAMETER_VALUE_NOT_SUPPORTED, "query", "null"));
        }

        Allocate();
        SetLeaf(false);
        Add(query);
    }

    public virtual IQueryNode GetChild()
    {
        return GetChildren()[0];
    }

    public override string ToString()
    {
        return "<group>" + "\n" + GetChild().ToString() + "\n</group>";
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChild() == null)
            return "";
        return "( " + GetChild().ToQueryString(escapeSyntaxParser) + " )";
    }

    public override IQueryNode CloneTree()
    {
        return base.CloneTree();
    }

    public virtual void SetChild(IQueryNode child)
    {
        IList<IQueryNode> list = new List();
        list.Add(child);
        this.Set(list);
    }
}
