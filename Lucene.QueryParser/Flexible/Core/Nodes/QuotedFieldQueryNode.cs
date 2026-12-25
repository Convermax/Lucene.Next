using Lucene.QueryParsers.Flexible.Core.Parser;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="QuotedFieldQueryNode"/> represents phrase query. Example: "life is great"
/// </summary>
public class QuotedFieldQueryNode : FieldQueryNode
{
    /// <summary>
    /// </summary>
    /// <param name="field">- field name</param>
    /// <param name="text">- value</param>
    /// <param name="begin">- position in the query string</param>
    /// <param name="end">- position in the query string</param>
    public QuotedFieldQueryNode(ICharSequence field, ICharSequence text, int begin, int end) : base(field, text, begin, end)
    {
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escaper)
    {
        if (IsDefaultField(this.field))
        {
            return CharBuffer.Wrap("\"" + GetTermEscapeQuoted(escaper) + "\"");
        }
        else
        {
            return CharBuffer.Wrap(this.field + ":" + "\"" + GetTermEscapeQuoted(escaper) + "\"");
        }
    }

    public override string ToString()
    {
        return "<quotedfield start='" + JavaText.Format(this.begin) + "' end='" + JavaText.Format(this.end) + "' field='" + this.field + "' term='" + this.text + "'/>";
    }

    public override QuotedFieldQueryNode CloneTree()
    {
        QuotedFieldQueryNode clone = (QuotedFieldQueryNode)(base.CloneTree());
        // nothing to do here
        return clone;
    }
}
