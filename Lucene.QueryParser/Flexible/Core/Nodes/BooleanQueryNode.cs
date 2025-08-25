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
public class BooleanQueryNode : QueryNodeImpl
{
    /// <summary>
    /// </summary>
    /// <param name = "clauses">- the query nodes to be and'ed</param>
    public BooleanQueryNode(IList<QueryNode> clauses)
    {
        SetLeaf(false);
        Allocate();
        Set(clauses);
    }

    public override string ToString()
    {
        if (GetChildren() == null || GetChildren().Count == 0)
            return "<boolean operation='default'/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<boolean operation='default'>");
        foreach (QueryNode child in GetChildren())
        {
            sb.Append("\n");
            sb.Append(child.ToString());
        }

        sb.Append("\n</boolean>");
        return sb.ToString();
    }

    public override CharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChildren() == null || GetChildren().Count == 0)
            return "";
        StringBuilder sb = new StringBuilder();
        string filler = "";
        foreach (QueryNode child in GetChildren())
        {
            sb.Append(filler).Append(child.ToQueryString(escapeSyntaxParser));
            filler = " ";
        }

        // in case is root or the parent is a group node avoid parenthesis
        if ((GetParent() != null && GetParent() is GroupQueryNode) || IsRoot())
            return sb.ToString();
        else
            return "( " + sb.ToString() + " )";
    }

    public override QueryNode CloneTree()
    {
        BooleanQueryNode clone = (BooleanQueryNode)(base.CloneTree());
        return clone;
    }
}