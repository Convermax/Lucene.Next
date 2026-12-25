using Lucene.QueryParsers.Flexible.Core.Parser;
using System.Text;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="AnyQueryNode"/> represents an ANY operator performed on a list of nodes.
/// </summary>
public class AnyQueryNode : AndQueryNode
{
    private ICharSequence field;
    private int minimumMatchingElements;
    /// <summary>
    /// </summary>
    /// <param name="clauses">- the query nodes to be or'ed</param>
    public AnyQueryNode(IList<IQueryNode> clauses, ICharSequence field, int minimumMatchingElements) : base(clauses)
    {
        this.field = field;
        this.minimumMatchingElements = minimumMatchingElements;
        if (clauses != null)
        {
            foreach (IQueryNode clause in clauses)
            {
                if (clause is FieldQueryNode)
                {
                    ((FieldQueryNode)(clause)).toQueryStringIgnoreFields = true;
                    ((FieldQueryNode)(clause)).SetField(field);
                }
            }
        }
    }

    public virtual int MinimumMatchingElements => this.minimumMatchingElements;

    /// <summary>
    /// </summary>
    /// <returns>the field or null if the field is unspecified</returns>
    public virtual ICharSequence Field => this.field;

    /// <summary>
    /// </summary>
    /// <returns>the field as a String or null if the field is unspecified</returns>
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
    /// <param name="field">- the field to set</param>
    public virtual void SetField(ICharSequence field)
    {
        this.field = field;
    }

    public override IQueryNode CloneTree()
    {
        AnyQueryNode clone = (AnyQueryNode)(base.CloneTree());
        clone.field = this.field;
        clone.minimumMatchingElements = this.minimumMatchingElements;
        return clone;
    }

    public override string ToString()
    {
        if (GetChildren() == null || GetChildren().IsEmpty())
            return "<any field='" + this.field + "'  matchelements=" + JavaText.Format(this.minimumMatchingElements) + "/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<any field='").Append(this.field).Append("'  matchelements=").Append(JavaText.Format(this.minimumMatchingElements)).Append('>');
        foreach (IQueryNode clause in GetChildren())
        {
            sb.Append("\n");
            sb.Append(clause.ToString());
        }

        sb.Append("\n</any>");
        return sb.ToString();
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        string anySTR = "ANY " + JavaText.Format(this.minimumMatchingElements);
        StringBuilder sb = new StringBuilder();
        if (GetChildren() == null || GetChildren().IsEmpty())
        {
        }
        else
        {
            string filler = "";
            foreach (IQueryNode clause in GetChildren())
            {
                sb.Append(filler).Append(clause.ToQueryString(escapeSyntaxParser));
                filler = " ";
            }
        }

        if (IsDefaultField(this.field))
        {
            return CharBuffer.Wrap("( " + sb + " ) " + anySTR);
        }
        else
        {
            return CharBuffer.Wrap(this.field + ":(( " + sb + " ) " + anySTR + ")");
        }
    }
}
