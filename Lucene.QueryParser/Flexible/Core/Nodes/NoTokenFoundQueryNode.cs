using Lucene.QueryParsers.Flexible.Core.Parser;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="NoTokenFoundQueryNode"/> is used if a term is convert into no tokens by the
/// tokenizer/lemmatizer/analyzer (null).
/// </summary>
public class NoTokenFoundQueryNode : DeletedQueryNode
{
    public NoTokenFoundQueryNode() : base()
    {
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escaper)
    {
        return CharBuffer.Wrap("[NTF]");
    }

    public override string ToString()
    {
        return "<notokenfound/>";
    }

    public override IQueryNode CloneTree()
    {
        NoTokenFoundQueryNode clone = (NoTokenFoundQueryNode)(base.CloneTree());
        return clone;
    }
}
