using Lucene.Queryparser.Flexible.Core;
using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Queryparser.Flexible.Messages;
// javadocs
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

namespace Lucene.Queryparser.Flexible.Core.Nodes;

public class PhraseSlopQueryNode : QueryNodeImpl, FieldableNode
{
    private int value;
    /// <summary>
    /// </summary>
    /// <exception cref = "QueryNodeError">throw in overridden method to disallow</exception>
    public PhraseSlopQueryNode(QueryNode query, int value)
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

    public virtual QueryNode GetChild()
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

    public override ICharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChild() == null)
            return "";
        return GetChild().ToQueryString(escapeSyntaxParser) + "~" + GetValueString();
    }

    public override QueryNode CloneTree()
    {
        PhraseSlopQueryNode clone = (PhraseSlopQueryNode)(base.CloneTree());
        clone.value = this.value;
        return clone;
    }

    public virtual ICharSequence GetField()
    {
        QueryNode child = GetChild();
        if (child is FieldableNode fieldableNode)
        {
            return fieldableNode.GetField();
        }

        return null;
    }

    public virtual void SetField(ICharSequence fieldName)
    {
        QueryNode child = GetChild();
        if (child is FieldableNode fieldableNode)
        {
            fieldableNode.SetField(fieldName);
        }
    }
}
