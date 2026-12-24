using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Search;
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

public class MultiPhraseQueryNode : QueryNodeImpl, FieldableNode
{
    public MultiPhraseQueryNode()
    {
        SetLeaf(false);
        Allocate();
    }

    public override string ToString()
    {
        if (GetChildren() == null || GetChildren().Count == 0)
            return "<multiPhrase/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<multiPhrase>");
        foreach (QueryNode child in GetChildren())
        {
            sb.Append("\n");
            sb.Append(child.ToString());
        }

        sb.Append("\n</multiPhrase>");
        return sb.ToString();
    }

    public override ICharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChildren() == null || GetChildren().Count == 0)
            return "";
        StringBuilder sb = new StringBuilder();
        string filler = "";
        foreach (QueryNode child in GetChildren())
        {
            sb.Append(filler).Append(child.ToQueryString(escapeSyntaxParser));
            filler = ",";
        }

        return "[MTP[" + sb.ToString() + "]]";
    }

    public override QueryNode CloneTree()
    {
        MultiPhraseQueryNode clone = (MultiPhraseQueryNode)(base.CloneTree());
        return clone;
    }

    public virtual ICharSequence GetField()
    {
        IList<QueryNode> children = GetChildren();
        if (children == null || children.Count == 0)
        {
            return null;
        }
        else
        {
            return ((FieldableNode)(children[0])).GetField();
        }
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
