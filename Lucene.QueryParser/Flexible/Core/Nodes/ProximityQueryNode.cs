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
/// <para>
/// A <see cref="ProximityQueryNode"/> represents a query where the terms should meet specific distance
/// conditions. (a b c) WITHIN [SENTENCE|PARAGRAPH|NUMBER] [INORDER] ("a" "b" "c") WITHIN
/// [SENTENCE|PARAGRAPH|NUMBER] [INORDER]
/// </para>
/// <para>
/// TODO: Add this to the future standard Lucene parser/processor/builder
/// </para>
/// </summary>
public class ProximityQueryNode : BooleanQueryNode
{
    /// <summary>
    /// Distance condition: PARAGRAPH, SENTENCE, or NUMBER
    /// </summary>
    public enum Type
    {
        // PARAGRAPH {
        //
        //     @Override
        //     ICharSequence toQueryString() {
        //         return "WITHIN PARAGRAPH";
        //     }
        // }
        //
        PARAGRAPH,
        // SENTENCE {
        //
        //     @Override
        //     ICharSequence toQueryString() {
        //         return "WITHIN SENTENCE";
        //     }
        // }
        //
        SENTENCE,
        // NUMBER {
        //
        //     @Override
        //     ICharSequence toQueryString() {
        //         return "WITHIN";
        //     }
        // }
        //
        NUMBER
        // --------------------
        // TODO enum body members
        // abstract ICharSequence toQueryString();
        // --------------------
    }

    /// <summary>
    /// utility class containing the distance condition and number
    /// </summary>
    public class ProximityType
    {
        internal int pDistance;
        internal Type pType;
        public ProximityType(Type type) : this(type, 0)
        {
        }

        public ProximityType(Type type, int distance)
        {
            this.pType = type;
            this.pDistance = distance;
        }
    }

    private Type proximityType;
    private int distance = -1;
    private readonly bool inorder;
    private ICharSequence field;
    /// <summary>
    /// </summary>
    /// <param name = "clauses">- QueryNode children</param>
    /// <param name = "field">- field name</param>
    /// <param name = "type">- type of proximity query</param>
    /// <param name = "distance">- positive integer that specifies the distance</param>
    /// <param name = "inorder">- true, if the tokens should be matched in the order of the clauses</param>
    public ProximityQueryNode(IList<IQueryNode> clauses, ICharSequence field, Type type, int distance, bool inorder) : base(clauses)
    {
        SetLeaf(false);
        this.proximityType = type;
        this.inorder = inorder;
        this.field = field;
        if (type == Type.NUMBER)
        {
            if (distance <= 0)
            {
                throw new QueryNodeError(new MessageImpl(QueryParserMessages.PARAMETER_VALUE_NOT_SUPPORTED, "distance", distance));
            }
            else
            {
                this.distance = distance;
            }
        }

        ClearFields(clauses, field);
    }

    /// <summary>
    /// </summary>
    /// <param name = "clauses">- QueryNode children</param>
    /// <param name = "field">- field name</param>
    /// <param name = "type">- type of proximity query</param>
    /// <param name = "inorder">- true, if the tokens should be matched in the order of the clauses</param>
    public ProximityQueryNode(IList<IQueryNode> clauses, ICharSequence field, Type type, bool inorder) : this(clauses, field, type, -1, inorder)
    {
    }

    private static void ClearFields(IList<IQueryNode> nodes, ICharSequence field)
    {
        if (nodes == null || nodes.Count == 0)
            return;
        foreach (IQueryNode clause in nodes)
        {
            if (clause is FieldQueryNode)
            {
                ((FieldQueryNode)(clause)).toQueryStringIgnoreFields = true;
                ((FieldQueryNode)(clause)).SetField(field);
            }
        }
    }

    public virtual Type GetProximityType()
    {
        return this.proximityType;
    }

    public override string ToString()
    {
        string distanceSTR = ((this.distance == -1) ? ("") : (" distance='" + this.distance) + "'");
        if (GetChildren() == null || GetChildren().Count == 0)
            return "<proximity field='" + this.field + "' inorder='" + JavaText.Format(this.inorder) + "' type='" + this.proximityType.ToString() + "'" + distanceSTR + "/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<proximity field='").Append(this.field).Append("' inorder='").Append(JavaText.Format(this.inorder)).Append("' type='").Append(this.proximityType.ToString()).Append("'").Append(distanceSTR).Append(">");
        foreach (IQueryNode child in GetChildren())
        {
            sb.Append("\n");
            sb.Append(child.ToString());
        }

        sb.Append("\n</proximity>");
        return sb.ToString();
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        string withinSTR = this.proximityType.ToQueryString() + ((this.distance == -1) ? ("") : (" " + this.distance)) + ((this.inorder) ? (" INORDER") : (""));
        StringBuilder sb = new StringBuilder();
        if (GetChildren() == null || GetChildren().Count == 0)
        {
        }
        else
        {
            string filler = "";
            foreach (IQueryNode child in GetChildren())
            {
                sb.Append(filler).Append(child.ToQueryString(escapeSyntaxParser));
                filler = " ";
            }
        }

        if (IsDefaultField(this.field))
        {
            return "( " + sb.ToString() + " ) " + withinSTR;
        }
        else
        {
            return this.field + ":(( " + sb.ToString() + " ) " + withinSTR + ")";
        }
    }

    public override IQueryNode CloneTree()
    {
        ProximityQueryNode clone = (ProximityQueryNode)(base.CloneTree());
        clone.proximityType = this.proximityType;
        clone.distance = this.distance;
        clone.field = this.field;
        return clone;
    }

    /// <summary>
    /// </summary>
    /// <returns>the distance</returns>
    public virtual int GetDistance()
    {
        return this.distance;
    }

    /// <summary>
    /// returns null if the field was not specified in the query string
    /// </summary>
    /// <returns>the field</returns>
    public virtual ICharSequence GetField()
    {
        return this.field;
    }

    /// <summary>
    /// returns null if the field was not specified in the query string
    /// </summary>
    /// <returns>the field</returns>
    public virtual string GetFieldAsString()
    {
        if (this.field == null)
            return null;
        else
            return this.field.ToString();
    }

    /// <summary>
    /// </summary>
    /// <param name = "field">the field to set</param>
    public virtual void SetField(ICharSequence field)
    {
        this.field = field;
    }

    /// <summary>
    /// </summary>
    /// <returns>terms must be matched in the specified order</returns>
    public virtual bool IsInOrder()
    {
        return this.inorder;
    }
}
