using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.Search;
using Lucene.Util;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// A <see cref="RegexpQueryNode"/> represents <see cref="RegexpQuery"/> query Examples: /[a-z]|[0-9]/
/// </summary>
public class RegexpQueryNode : QueryNodeImpl, ITextableQueryNode, IFieldableNode
{
    private ICharSequence text;
    private ICharSequence field;
    /// <summary>
    /// </summary>
    /// <param name="field">- field name</param>
    /// <param name="text">- value that contains a regular expression</param>
    /// <param name="begin">- position in the query string</param>
    /// <param name="end">- position in the query string</param>
    public RegexpQueryNode(ICharSequence field, ICharSequence text, int begin, int end)
    {
        this.field = field;
        this.text = text.Subsequence(begin, end - begin);
    }

    /// <summary>
    /// </summary>
    /// <param name="field">- field name</param>
    /// <param name="text">- value that contains a regular expression</param>
    public RegexpQueryNode(ICharSequence field, ICharSequence text) : this(field, text, 0, text.Length)
    {
    }

    public virtual BytesRef TextToBytesRef()
    {
        return new BytesRef(text);
    }

    public override string ToString()
    {
        return "<regexp field='" + this.field + "' term='" + this.text + "'/>";
    }

    public override RegexpQueryNode CloneTree()
    {
        RegexpQueryNode clone = (RegexpQueryNode)(base.CloneTree());
        clone.field = this.field;
        clone.text = this.text;
        return clone;
    }

    public virtual ICharSequence Text
    {
        get => text;
        set => this.text = value;
    }

    public virtual ICharSequence Field => this.field;

    public virtual string FieldAsString => this.field.ToString();

    public virtual void SetField(ICharSequence field)
    {
        this.field = field;
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        return CharBuffer.Wrap(IsDefaultField(field) ? "/" + text + "/" : field + ":/" + text + "/");
    }
}
