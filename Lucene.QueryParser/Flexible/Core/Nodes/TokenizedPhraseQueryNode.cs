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
/// A <see cref="TokenizedPhraseQueryNode"/> represents a node created by a code that
/// tokenizes/lemmatizes/analyzes.
/// </summary>
public class TokenizedPhraseQueryNode : QueryNodeImpl, FieldableNode
{
    public TokenizedPhraseQueryNode()
    {
        SetLeaf(false);
        Allocate();
    }

    public override string ToString()
    {
        IList<QueryNode> children = GetChildren();
        if (children == null || children.IsEmpty())
            return "<tokenizedphrase/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<tokenizedphrase>");
        foreach (QueryNode child in children)
        {
            sb.Append("\n");
            sb.Append(child.ToString());
        }

        sb.Append("\n</tokenizedphrase>");
        return sb.ToString();
    }

    // This text representation is not re-parseable
    public override ICharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        IList<QueryNode> children = GetChildren();
        if (children == null || children.IsEmpty())
            return "";
        StringBuilder sb = new StringBuilder();
        string filler = "";
        foreach (QueryNode child in children)
        {
            sb.Append(filler).Append(child.ToQueryString(escapeSyntaxParser));
            filler = ",";
        }

        return "[TP[" + sb + "]]";
    }

    public override QueryNode CloneTree()
    {
        TokenizedPhraseQueryNode clone = (TokenizedPhraseQueryNode)(base.CloneTree());
        return clone;
    }

    public virtual ICharSequence GetField()
    {
        IList<QueryNode> children = GetChildren();
        if (children != null)
        {
            foreach (QueryNode child in children)
            {
                if (child is FieldableNode fieldableNode)
                {
                    return fieldableNode.GetField();
                }
            }
        }

        return null;
    }

    public virtual void SetField(ICharSequence fieldName)
    {
        IList<QueryNode> children = GetChildren();
        if (children != null)
        {
            foreach (QueryNode child in children)
            {
                if (child is FieldableNode fieldableNode)
                {
                    fieldableNode.SetField(fieldName);
                }
            }
        }
    }
}
