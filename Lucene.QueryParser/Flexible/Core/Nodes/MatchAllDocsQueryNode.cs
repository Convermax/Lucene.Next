using Lucene.QueryParsers.Flexible.Core.Parser;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// A <see cref="MatchAllDocsQueryNode"/> indicates that a query node tree or subtree will match all
/// documents if executed in the index.
/// </summary>
public class MatchAllDocsQueryNode : QueryNodeImpl
{
    public MatchAllDocsQueryNode()
    {
    }

    public override string ToString()
    {
        return "<matchAllDocs field='*' term='*'/>";
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        return CharBuffer.Wrap("*:*");
    }

    public override MatchAllDocsQueryNode CloneTree()
    {
        MatchAllDocsQueryNode clone = (MatchAllDocsQueryNode)(base.CloneTree());
        return clone;
    }
}
