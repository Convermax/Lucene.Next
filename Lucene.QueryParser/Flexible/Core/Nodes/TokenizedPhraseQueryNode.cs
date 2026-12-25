using Lucene.QueryParsers.Flexible.Core.Parser;
using System.Text;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="TokenizedPhraseQueryNode"/> represents a node created by a code that
/// tokenizes/lemmatizes/analyzes.
/// </summary>
public class TokenizedPhraseQueryNode : QueryNodeImpl, IFieldableNode
{
    public TokenizedPhraseQueryNode()
    {
        IsLeaf = false;
        Allocate();
    }

    public override string ToString()
    {
        IList<IQueryNode> children = GetChildren();
        if (children == null || children.IsEmpty())
            return "<tokenizedphrase/>";
        StringBuilder sb = new StringBuilder();
        sb.Append("<tokenizedphrase>");
        foreach (IQueryNode child in children)
        {
            sb.Append("\n");
            sb.Append(child.ToString());
        }

        sb.Append("\n</tokenizedphrase>");
        return sb.ToString();
    }

    // This text representation is not re-parseable
    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        IList<IQueryNode> children = GetChildren();
        if (children == null || children.IsEmpty())
            return CharBuffer.Wrap("");
        StringBuilder sb = new StringBuilder();
        string filler = "";
        foreach (IQueryNode child in children)
        {
            sb.Append(filler).Append(child.ToQueryString(escapeSyntaxParser));
            filler = ",";
        }

        return CharBuffer.Wrap("[TP[" + sb + "]]");
    }

    public override IQueryNode CloneTree()
    {
        TokenizedPhraseQueryNode clone = (TokenizedPhraseQueryNode)(base.CloneTree());
        return clone;
    }

    public virtual ICharSequence Field
    {
        get
        {
            IList<IQueryNode> children = GetChildren();
            if (children != null)
            {
                foreach (IQueryNode child in children)
                {
                    if (child is IFieldableNode fieldableNode)
                    {
                        return fieldableNode.Field;
                    }
                }
            }

            return null;
        }
    }

    public virtual void SetField(ICharSequence fieldName)
    {
        IList<IQueryNode> children = GetChildren();
        if (children != null)
        {
            foreach (IQueryNode child in children)
            {
                if (child is IFieldableNode fieldableNode)
                {
                    fieldableNode.SetField(fieldName);
                }
            }
        }
    }
}
