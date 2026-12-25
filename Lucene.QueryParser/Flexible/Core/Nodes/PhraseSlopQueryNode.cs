using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Messages;
// javadocs
using Lucene.Search;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// Query node for <see cref="PhraseQuery"/>'s slop factor.
/// </summary>
public class PhraseSlopQueryNode : QueryNodeImpl, IFieldableNode
{
    private int value;
    /// <summary>
    /// </summary>
    /// <exception cref="QueryNodeError">throw in overridden method to disallow</exception>
    public PhraseSlopQueryNode(IQueryNode query, int value)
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
        return "<phraseslop value='" + GetValueString() + "'>" + "\n" + Child.ToString() + "\n</phraseslop>";
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        if (Child == null)
            return CharBuffer.Wrap("");
        return CharBuffer.Wrap(Child.ToQueryString(escapeSyntaxParser) + "~" + GetValueString());
    }

    public override IQueryNode CloneTree()
    {
        PhraseSlopQueryNode clone = (PhraseSlopQueryNode)(base.CloneTree());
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
