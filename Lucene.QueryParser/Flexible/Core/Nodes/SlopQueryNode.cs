using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Messages;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// <para>
/// A <see cref="SlopQueryNode"/> represents phrase query with a slop.
/// </para>
/// <para>
/// From Lucene FAQ: Is there a way to use a proximity operator (like near or within) with Lucene?
/// There is a variable called slop that allows you to perform NEAR/WITHIN-like queries. By default,
/// slop is set to 0 so that only exact phrases will match. When using TextParser you can use this
/// syntax to specify the slop: "doug cutting"~2 will find documents that contain "doug cutting" as
/// well as ones that contain "cutting doug".
/// </para>
/// </summary>
public class SlopQueryNode : QueryNodeImpl, IFieldableNode
{
    private int value;
    /// <summary>
    /// </summary>
    /// <param name="query">- QueryNode Tree with the phrase</param>
    /// <param name="value">- slop value</param>
    public SlopQueryNode(IQueryNode query, int value)
    {
        if (query == null)
        {
            throw new QueryNodeError(new MessageImpl(QueryParserMessages.NodeActionNotSupported, "query", "null"));
        }

        this.value = value;
        IsLeaf = false;
        Allocate();
        Add(query);
    }

    public virtual IQueryNode Child => GetChildren()[0];

    public virtual int Value => this.value;

    private ICharSequence GetValueString()
    {
        float f = this.value;
        if (f == (long)f)
            return CharBuffer.Wrap(JavaText.Format((long)f));
        else
            return CharBuffer.Wrap(JavaText.Format(f));
    }

    public override string ToString()
    {
        return "<slop value='" + GetValueString() + "'>" + "\n" + Child.ToString() + "\n</slop>";
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        if (Child == null)
            return CharBuffer.Wrap("");
        return CharBuffer.Wrap(Child.ToQueryString(escapeSyntaxParser) + "~" + GetValueString());
    }

    public override IQueryNode CloneTree()
    {
        SlopQueryNode clone = (SlopQueryNode)(base.CloneTree());
        clone.value = this.value;
        return clone;
    }

    public virtual ICharSequence Field
    {
        get
        {
            IQueryNode child = Child;
            if (child is IFieldableNode fieldableNode)
            {
                return fieldableNode.Field;
            }

            return null;
        }
    }

    public virtual void SetField(ICharSequence fieldName)
    {
        IQueryNode child = Child;
        if (child is IFieldableNode fieldableNode)
        {
            fieldableNode.SetField(fieldName);
        }
    }
}
