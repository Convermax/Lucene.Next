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

    public override string ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        return "*:*";
    }

    public override MatchAllDocsQueryNode CloneTree()
    {
        MatchAllDocsQueryNode clone = (MatchAllDocsQueryNode)(base.CloneTree());
        return clone;
    }
}
