using Lucene.QueryParsers.Flexible.Core;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Messages;
// javadocs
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

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// Query node for <see cref="PhraseQuery"/>'s slop factor.
/// </summary>
public class PhraseSlopQueryNode : QueryNodeImpl, IFieldableNode
{
    private int value;
    /// <summary>
    /// </summary>
    /// <exception cref = "QueryNodeError">throw in overridden method to disallow</exception>
    public PhraseSlopQueryNode(IQueryNode query, int value)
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

    public virtual IQueryNode GetChild()
    {
        return GetChildren()[0];
    }

    public virtual int GetValue()
    {
        return this.value;
    }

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
        return "<phraseslop value='" + GetValueString() + "'>" + "\n" + GetChild().ToString() + "\n</phraseslop>";
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChild() == null)
            return "";
        return GetChild().ToQueryString(escapeSyntaxParser) + "~" + GetValueString();
    }

    public override IQueryNode CloneTree()
    {
        PhraseSlopQueryNode clone = (PhraseSlopQueryNode)(base.CloneTree());
        clone.value = this.value;
        return clone;
    }

    public virtual ICharSequence GetField()
    {
        IQueryNode child = GetChild();
        if (child is IFieldableNode fieldableNode)
        {
            return fieldableNode.GetField();
        }

        return null;
    }

    public virtual void SetField(ICharSequence fieldName)
    {
        IQueryNode child = GetChild();
        if (child is IFieldableNode fieldableNode)
        {
            fieldableNode.SetField(fieldName);
        }
    }
}
