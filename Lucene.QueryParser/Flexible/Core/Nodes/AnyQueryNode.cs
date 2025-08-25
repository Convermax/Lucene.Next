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
public class AnyQueryNode : AndQueryNode
{
    private CharSequence field;
    private int minimumMatchingElements;
    /// <summary>
    /// </summary>
    /// <param name = "clauses">- the query nodes to be or'ed</param>
    public AnyQueryNode(IList<QueryNode> clauses, CharSequence field, int minimumMatchingElements) : base(clauses)
    {
        this.field = field;
        this.minimumMatchingElements = minimumMatchingElements;
        if (clauses != null)
        {
            foreach (QueryNode clause in clauses)
            {
                if (clause is FieldQueryNode)
                {
                    ((FieldQueryNode)(clause)).toQueryStringIgnoreFields = true;
                    ((FieldQueryNode)(clause)).SetField(field);
                }
            }
        }
    }

    public virtual int GetMinimumMatchingElements()
    {
        return this.minimumMatchingElements;
    }

    /// <summary>
    /// returns null if the field was not specified
    /// </summary>
    /// <returns>the field</returns>
    public virtual CharSequence GetField()
    {
        return this.field;
    }

    /// <summary>
    /// returns - null if the field was not specified
    /// </summary>
    /// <returns>the field as a String</returns>
    public virtual string GetFieldAsString()
    {
        if (this.field == null)
            return null;
        else
            return this.field.ToString();
    }

    /// <summary>
    /// </summary>
    /// <param name = "field">- the field to set</param>
    public virtual void SetField(CharSequence field)
    {
        this.field = field;
    }

    public override QueryNode CloneTree()
    {
        AnyQueryNode clone = (AnyQueryNode)(base.CloneTree());
        clone.field = this.field;
        clone.minimumMatchingElements = this.minimumMatchingElements;
        return clone;
    }

    public override string ToString()
    {
        if (GetChildren() == null || GetChildren().IsEmpty())
            return "<any field='" + this.field + "'  matchelements=" + this.minimumMatchingElements + "/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<any field='").Append(this.field).Append("'  matchelements=").Append(this.minimumMatchingElements).Append('>');
        foreach (QueryNode clause in GetChildren())
        {
            sb.Append("\n");
            sb.Append(clause.ToString());
        }

        sb.Append("\n</any>");
        return sb.ToString();
    }

    public override CharSequence ToQueryString(EscapeQuerySyntax escapeSyntaxParser)
    {
        string anySTR = "ANY " + this.minimumMatchingElements;
        StringBuilder sb = new StringBuilder();
        if (GetChildren() == null || GetChildren().IsEmpty())
        {
        }
        else
        {
            string filler = "";
            foreach (QueryNode clause in GetChildren())
            {
                sb.Append(filler).Append(clause.ToQueryString(escapeSyntaxParser));
                filler = " ";
            }
        }

        if (IsDefaultField(this.field))
        {
            return "( " + sb + " ) " + anySTR;
        }
        else
        {
            return this.field + ":(( " + sb + " ) " + anySTR + ")";
        }
    }
}