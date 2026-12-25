using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;

namespace Lucene.QueryParsers.Flexible.Standard.Nodes;

/// <summary>
/// Node that represents a minimum-should-match restriction on a <see cref="GroupQueryNode"/>.
/// </summary>
public class MinShouldMatchNode : QueryNodeImpl
{
    public readonly int MinShouldMatch;
    public readonly GroupQueryNode GroupQueryNode;
    public MinShouldMatchNode(int minShouldMatch, GroupQueryNode groupQueryNode)
    {
        this.MinShouldMatch = minShouldMatch;
        this.GroupQueryNode = groupQueryNode;
        this.IsLeaf = false;
        this.Allocate();
        Add(groupQueryNode);
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        return CharBuffer.Wrap(GroupQueryNode.ToQueryString(escapeSyntaxParser) + "@" + MinShouldMatch);
    }
}
