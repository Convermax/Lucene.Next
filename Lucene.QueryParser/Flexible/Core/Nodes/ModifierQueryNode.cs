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
/// A <see cref="ModifierQueryNode"/> indicates the modifier value (+,-,?,NONE) for each term on the query
/// string. For example "+t1 -t2 t3" will have a tree of:
///
/// &lt;blockquote&gt;
/// &lt;BooleanQueryNode&gt; &lt;ModifierQueryNode modifier="MOD_REQ"&gt; &lt;t1/&gt;
/// &lt;/ModifierQueryNode&gt; &lt;ModifierQueryNode modifier="MOD_NOT"&gt; &lt;t2/&gt;
/// &lt;/ModifierQueryNode&gt; &lt;t3/&gt; &lt;/BooleanQueryNode&gt;
/// &lt;/blockquote&gt;
/// </summary>
public class ModifierQueryNode : QueryNodeImpl
{
    /// <summary>
    /// Modifier type: such as required (REQ), prohibited (NOT)
    /// </summary>
    public enum Modifier
    {
        MOD_NONE,
        MOD_NOT,
        MOD_REQ
        // --------------------
        // TODO enum body members
        // @Override
        // public String toString() {
        //     switch(this) {
        //         case MOD_NONE:
        //             return "MOD_NONE";
        //         case MOD_NOT:
        //             return "MOD_NOT";
        //         case MOD_REQ:
        //             return "MOD_REQ";
        //     }
        //     // this code is never executed
        //     return "MOD_DEFAULT";
        // }
        // public String toDigitString() {
        //     switch(this) {
        //         case MOD_NONE:
        //             return "";
        //         case MOD_NOT:
        //             return "-";
        //         case MOD_REQ:
        //             return "+";
        //     }
        //     // this code is never executed
        //     return "";
        // }
        // public String toLargeString() {
        //     switch(this) {
        //         case MOD_NONE:
        //             return "";
        //         case MOD_NOT:
        //             return "NOT ";
        //         case MOD_REQ:
        //             return "+";
        //     }
        //     // this code is never executed
        //     return "";
        // }
        // --------------------
    }

    private Modifier modifier;
    /// <summary>
    /// Used to store the modifier value on the original query string
    /// </summary>
    /// <param name = "query">- QueryNode subtree</param>
    /// <param name = "mod">- Modifier Value</param>
    public ModifierQueryNode(IQueryNode query, Modifier mod)
    {
        if (query == null)
        {
            throw new QueryNodeError(new MessageImpl(QueryParserMessages.PARAMETER_VALUE_NOT_SUPPORTED, "query", "null"));
        }

        Allocate();
        SetLeaf(false);
        Add(query);
        this.modifier = mod;
    }

    public virtual IQueryNode GetChild()
    {
        return GetChildren()[0];
    }

    public virtual Modifier GetModifier()
    {
        return this.modifier;
    }

    public override string ToString()
    {
        return "<modifier operation='" + this.modifier.ToString() + "'>" + "\n" + GetChild().ToString() + "\n</modifier>";
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChild() == null)
            return "";
        string leftParenthensis = "";
        string rightParenthensis = "";
        if (GetChild() != null && GetChild() is ModifierQueryNode)
        {
            leftParenthensis = "(";
            rightParenthensis = ")";
        }

        if (GetChild() is BooleanQueryNode)
        {
            return this.modifier.ToLargeString() + leftParenthensis + GetChild().ToQueryString(escapeSyntaxParser) + rightParenthensis;
        }
        else
        {
            return this.modifier.ToDigitString() + leftParenthensis + GetChild().ToQueryString(escapeSyntaxParser) + rightParenthensis;
        }
    }

    public override IQueryNode CloneTree()
    {
        ModifierQueryNode clone = (ModifierQueryNode)(base.CloneTree());
        clone.modifier = this.modifier;
        return clone;
    }

    public virtual void SetChild(IQueryNode child)
    {
        IList<IQueryNode> list = new List();
        list.Add(child);
        this.Set(list);
    }
}
