using System.Text;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Messages;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// utility class containing the distance condition and number
/// </summary>
public class ProximityType
{
    internal int pDistance;
    internal ProximityQueryNode.Type pType;
    public ProximityType(ProximityQueryNode.Type type) : this(type, 0)
    {
    }

    public ProximityType(ProximityQueryNode.Type type, int distance)
    {
        this.pType = type;
        this.pDistance = distance;
    }
}

internal static class ProximityQueryNodeTypeExtensions
{
    internal static ICharSequence ToQueryString(this ProximityQueryNode.Type type)
    {
        return type switch
        {
            ProximityQueryNode.Type.Paragraph => CharBuffer.Wrap("WITHIN PARAGRAPH"),
            ProximityQueryNode.Type.Sentence => CharBuffer.Wrap("WITHIN SENTENCE"),
            ProximityQueryNode.Type.Number => CharBuffer.Wrap("WITHIN"),
            _ => throw new ArgumentException($"Invalid ProximityQueryNode.Type: {type}")
        };
    }
}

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
        Paragraph,
        Sentence,
        Number
    }

    private Type proximityType;
    private int distance = -1;
    private readonly bool inorder;
    private ICharSequence field;
    /// <summary>
    /// </summary>
    /// <param name="clauses">- QueryNode children</param>
    /// <param name="field">- field name</param>
    /// <param name="type">- type of proximity query</param>
    /// <param name="distance">- positive integer that specifies the distance</param>
    /// <param name="inorder">- true, if the tokens should be matched in the order of the clauses</param>
    public ProximityQueryNode(IList<IQueryNode> clauses, ICharSequence field, Type type, int distance, bool inorder) : base(clauses)
    {
        IsLeaf = false;
        this.proximityType = type;
        this.inorder = inorder;
        this.field = field;
        if (type == Type.Number)
        {
            if (distance <= 0)
            {
                throw new QueryNodeError(new MessageImpl(QueryParserMessages.ParameterValueNotSupported, "distance", distance));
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
    /// <param name="clauses">- QueryNode children</param>
    /// <param name="field">- field name</param>
    /// <param name="type">- type of proximity query</param>
    /// <param name="inorder">- true, if the tokens should be matched in the order of the clauses</param>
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

    public virtual Type ProximityType => this.proximityType;

    public override string ToString()
    {
        string distanceSTR = ((this.distance == -1) ? ("") : (" distance='" + JavaText.Format(this.distance)) + "'");
        if (GetChildren() == null || GetChildren().Count == 0)
            return "<proximity field='" + this.field + "' inorder='" + JavaText.Format(this.inorder) + "' type='" + this.proximityType.Name() + "'" + distanceSTR + "/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<proximity field='").Append(this.field).Append("' inorder='").Append(JavaText.Format(this.inorder)).Append("' type='").Append(this.proximityType.Name()).Append("'").Append(distanceSTR).Append(">");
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
        string withinSTR = this.proximityType.ToQueryString() + ((this.distance == -1) ? ("") : (" " + JavaText.Format(this.distance))) + ((this.inorder) ? (" INORDER") : (""));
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
            return CharBuffer.Wrap("( " + sb.ToString() + " ) " + withinSTR);
        }
        else
        {
            return CharBuffer.Wrap(this.field + ":(( " + sb.ToString() + " ) " + withinSTR + ")");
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
    public virtual int Distance => this.distance;

    /// <summary>
    /// returns null if the field was not specified in the query string
    /// </summary>
    public virtual ICharSequence Field
    {
        get => this.field;
        set => this.field = value;
    }

    /// <summary>
    /// returns null if the field was not specified in the query string
    /// </summary>
    /// <returns>the field</returns>
    public virtual string FieldAsString
    {
        get
        {
            if (this.field == null)
                return null;
            else
                return this.field.ToString();
        }
    }

    /// <summary>
    /// </summary>
    /// <returns>terms must be matched in the specified order</returns>
    public virtual bool IsInOrder => this.inorder;
}
