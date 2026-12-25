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
/// A <see cref="BooleanQueryNode"/> represents a list of elements which do not have an explicit boolean
/// operator defined between them. It can be used to express a boolean query that intends to use the
/// default boolean operator.
/// </summary>
public class BooleanQueryNode : QueryNodeImpl
{
    /// <summary>
    /// </summary>
    /// <param name = "clauses">- the query nodes to be and'ed</param>
    public BooleanQueryNode(IList<IQueryNode> clauses)
    {
        SetLeaf(false);
        Allocate();
        Set(clauses);
    }

    public override string ToString()
    {
        if (GetChildren() == null || GetChildren().IsEmpty())
            return "<boolean operation='default'/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<boolean operation='default'>");
        foreach (IQueryNode child in GetChildren())
        {
            sb.Append("\n");
            sb.Append(child.ToString());
        }

        sb.Append("\n</boolean>");
        return sb.ToString();
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChildren() == null || GetChildren().IsEmpty())
            return "";
        StringBuilder sb = new StringBuilder();
        string filler = "";
        foreach (IQueryNode child in GetChildren())
        {
            sb.Append(filler).Append(child.ToQueryString(escapeSyntaxParser));
            filler = " ";
        }

        // in case is root or the parent is a group node avoid parenthesis
        if ((GetParent() != null && GetParent() is GroupQueryNode) || IsRoot())
            return sb.ToString();
        else
            return "( " + sb + " )";
    }

    public override IQueryNode CloneTree()
    {
        return base.CloneTree();
    }
}
