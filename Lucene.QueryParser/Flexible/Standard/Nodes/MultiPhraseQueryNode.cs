using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.Search;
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
/// A <see cref="MultiPhraseQueryNode"/> indicates that its children should be used to build a <see cref="MultiPhraseQuery"/> instead of <see cref="PhraseQuery"/>.
/// </summary>
public class MultiPhraseQueryNode : QueryNodeImpl, IFieldableNode
{
    public MultiPhraseQueryNode()
    {
        IsLeaf = false;
        Allocate();
    }

    public override string ToString()
    {
        if (GetChildren() == null || GetChildren().Count == 0)
            return "<multiPhrase/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<multiPhrase>");
        foreach (IQueryNode child in GetChildren())
        {
            sb.Append("\n");
            sb.Append(child.ToString());
        }

        sb.Append("\n</multiPhrase>");
        return sb.ToString();
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChildren() == null || GetChildren().Count == 0)
            return "";
        StringBuilder sb = new StringBuilder();
        string filler = "";
        foreach (IQueryNode child in GetChildren())
        {
            sb.Append(filler).Append(child.ToQueryString(escapeSyntaxParser));
            filler = ",";
        }

        return "[MTP[" + sb.ToString() + "]]";
    }

    public override IQueryNode CloneTree()
    {
        MultiPhraseQueryNode clone = (MultiPhraseQueryNode)(base.CloneTree());
        return clone;
    }

    public virtual ICharSequence Field
    {
        get
        {
            IList<IQueryNode> children = GetChildren();
            if (children == null || children.Count == 0)
            {
                return null;
            }
            else
            {
                return ((IFieldableNode)(children[0])).Field;
            }
        }
    }

    public virtual void SetField(ICharSequence fieldName)
    {
        IList<IQueryNode> children = GetChildren();
        if (children != null)
        {
            foreach (IQueryNode child in children)
            {
                if (child is IFieldableNode fieldableNode)
                {
                    fieldableNode.SetField(fieldName);
                }
            }
        }
    }
}
