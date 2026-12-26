using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Util;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// A <see cref="WildcardQueryNode"/> represents wildcard query This does not apply to phrases. Examples:
/// <c>a*b*c Fl?w? m?ke*g</c>.
/// </summary>
public class WildcardQueryNode : FieldQueryNode
{
    /// <summary>
    /// </summary>
    /// <param name="field">- field name</param>
    /// <param name="text">- value that contains one or more wild card characters (? or *)</param>
    /// <param name="begin">- position in the query string</param>
    /// <param name="end">- position in the query string</param>
    public WildcardQueryNode(string field, string text, int begin, int end) : base(field, text, begin, end)
    {
    }

    public WildcardQueryNode(string field, UnescapedCharSequence text, int begin, int end) : base(field, text, begin, end)
    {
    }

    public WildcardQueryNode(FieldQueryNode fqn) : base(fqn.Field, fqn.Text, fqn.Begin, fqn.End)
    {
        this.UnescapedText = fqn.UnescapedText;
    }

    public override string ToQueryString(IEscapeQuerySyntax escaper)
    {
        if (IsDefaultField(this.field))
        {
            return this.text;
        }
        else
        {
            return this.field + ":" + this.text;
        }
    }

    public override string ToString()
    {
        return "<wildcard field='" + this.field + "' term='" + this.text + "'/>";
    }

    public override WildcardQueryNode CloneTree()
    {
        WildcardQueryNode clone = (WildcardQueryNode)(base.CloneTree());
        return clone;
    }
}
