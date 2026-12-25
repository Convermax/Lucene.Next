using Lucene.QueryParsers.Flexible.Core.Parser;
using System.Text;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="AndQueryNode"/> represents an AND boolean operation performed on a list of nodes.
/// </summary>
public class AndQueryNode : BooleanQueryNode
{
    /// <summary>
    /// </summary>
    /// <param name="clauses">- the query nodes to be and'ed</param>
    public AndQueryNode(IList<IQueryNode> clauses) : base(clauses)
    {
        if ((clauses == null) || (clauses.Count == 0))
        {
            throw new ArgumentException("AND query must have at least one clause");
        }
    }

    public override string ToString()
    {
        if (GetChildren() == null || GetChildren().Count == 0)
            return "<boolean operation='and'/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<boolean operation='and'>");
        foreach (IQueryNode child in GetChildren())
        {
            sb.Append("\n");
            sb.Append(child.ToString());
        }

        sb.Append("\n</boolean>");
        return sb.ToString();
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        if (GetChildren() == null || GetChildren().Count == 0)
            return CharBuffer.Wrap("");
        StringBuilder sb = new StringBuilder();
        string filler = "";
        foreach (IQueryNode child in GetChildren())
        {
            sb.Append(filler).Append(child.ToQueryString(escapeSyntaxParser));
            filler = " AND ";
        }

        // in case is root or the parent is a group node avoid parenthesis
        if ((Parent != null && Parent is GroupQueryNode) || IsRoot)
            return CharBuffer.Wrap(sb.ToString());
        else
            return CharBuffer.Wrap("( " + sb + " )");
    }
}
