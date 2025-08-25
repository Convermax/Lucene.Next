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
public class GroupQueryNode : QueryNodeImpl
{
    /// <summary>
    /// This QueryNode is used to identify parenthesis on the original query string
    /// </summary>
    public GroupQueryNode(QueryNode query)
    {
        if (query == null)
        {
            throw new QueryNodeError(new MessageImpl(QueryParserMessages.PARAMETER_VALUE_NOT_SUPPORTED, "query", "null"));
        }

        Allocate();
        SetLeaf(false);
        Add(query);
    }

    public virtual QueryNode GetChild()
    {
        return GetChildren()[0];
    }

    public override string ToString()
    {
        return "<group>" + "\n" + GetChild().ToString() + "\n</group>";
    }

    public override CharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChild() == null)
            return "";
        return "( " + GetChild().ToQueryString(escapeSyntaxParser) + " )";
    }

    public override QueryNode CloneTree()
    {
        GroupQueryNode clone = (GroupQueryNode)(base.CloneTree());
        return clone;
    }

    public virtual void SetChild(QueryNode child)
    {
        IList<QueryNode> list = new List();
        list.Add(child);
        this.Set(list);
    }
}