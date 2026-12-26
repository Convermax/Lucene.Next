using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Util;
using Lucene.QueryParsers.Flexible.Standard.Parser;
using System.Globalization;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="FieldQueryNode"/> represents a element that contains field/text tuple
/// </summary>
public class FieldQueryNode : QueryNodeImpl, IFieldValuePairQueryNode<string>, ITextableQueryNode
{
    /// <summary>
    /// The term's field
    /// </summary>
    protected string field;
    /// <summary>
    /// The term's text.
    /// </summary>
    protected string text;
    private UnescapedCharSequence? unescapedText;
    /// <summary>
    /// The term's begin position.
    /// </summary>
    protected int begin;
    /// <summary>
    /// The term's end position.
    /// </summary>
    protected int end;
    /// <summary>
    /// The term's position increment.
    /// </summary>
    protected int positionIncrement;
    /// <summary>
    /// </summary>
    /// <param name="field">- field name</param>
    /// <param name="text">- value</param>
    /// <param name="begin">- position in the query string</param>
    /// <param name="end">- position in the query string</param>
    public FieldQueryNode(string field, string text, int begin, int end)
    {
        this.field = field;
        this.text = text;
        this.unescapedText = null;
        this.begin = begin;
        this.end = end;
        this.IsLeaf = true;
    }

    public FieldQueryNode(string field, UnescapedCharSequence text, int begin, int end)
    {
        this.field = field;
        this.unescapedText = text;
        this.text = text?.ToString();
        this.begin = begin;
        this.end = end;
        this.IsLeaf = true;
    }

    public virtual bool WasEscaped(int index)
    {
        return this.unescapedText != null && this.unescapedText.WasEscaped(index);
    }

    internal UnescapedCharSequence? UnescapedText
    {
        get => this.unescapedText;
        set => this.unescapedText = value;
    }

    public virtual string GetTermEscaped(IEscapeQuerySyntax escaper)
    {
        if (this.unescapedText != null && escaper is EscapeQuerySyntaxImpl impl)
            return impl.Escape(this.unescapedText, CultureInfo.CurrentCulture, IEscapeQuerySyntax.Type.Normal);
        return escaper.Escape(this.text, CultureInfo.CurrentCulture, IEscapeQuerySyntax.Type.Normal);
    }

    protected virtual string GetTermEscapeQuoted(IEscapeQuerySyntax escaper)
    {
        if (this.unescapedText != null && escaper is EscapeQuerySyntaxImpl impl)
            return impl.Escape(this.unescapedText, CultureInfo.CurrentCulture, IEscapeQuerySyntax.Type.String);
        return escaper.Escape(this.text, CultureInfo.CurrentCulture, IEscapeQuerySyntax.Type.String);
    }

    public override string ToQueryString(IEscapeQuerySyntax escaper)
    {
        if (IsDefaultField(this.field))
        {
            return GetTermEscaped(escaper);
        }
        else
        {
            return this.field + ":" + GetTermEscaped(escaper);
        }
    }

    public override string ToString()
    {
        return "<field start='" + JavaText.Format(this.begin) + "' end='" + JavaText.Format(this.end) + "' field='" + this.field + "' text='" + this.text + "'/>";
    }

    /// <summary>
    /// </summary>
    /// <returns>the term</returns>
    public virtual string TextAsString
    {
        get
        {
            if (this.text == null)
                return null;
            else
                return this.text.ToString();
        }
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

    public virtual int Begin
    {
        get => this.begin;
        set => this.begin = value;
    }

    public virtual int End
    {
        get => this.end;
        set => this.end = value;
    }

    public virtual string Field => this.field;

    public virtual void SetField(string field)
    {
        this.field = field;
    }

    public virtual int PositionIncrement
    {
        get => this.positionIncrement;
        set => this.positionIncrement = value;
    }

    public virtual string Text
    {
        get => this.text;
        set
        {
            this.text = value;
            this.unescapedText = null;
        }
    }

    public override FieldQueryNode CloneTree()
    {
        FieldQueryNode fqn = (FieldQueryNode)(base.CloneTree());
        fqn.begin = this.begin;
        fqn.end = this.end;
        fqn.field = this.field;
        fqn.text = this.text;
        fqn.unescapedText = this.unescapedText;
        fqn.positionIncrement = this.positionIncrement;
        fqn.toQueryStringIgnoreFields = this.toQueryStringIgnoreFields;
        return fqn;
    }

    public virtual string Value => Text;

    public virtual void SetValue(string value)
    {
        Text = value;
    }
}
