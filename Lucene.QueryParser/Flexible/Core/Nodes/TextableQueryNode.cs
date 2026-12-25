namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// Interface for a node that has text as a <see cref="ICharSequence"/>
/// </summary>
public interface ITextableQueryNode
{
    ICharSequence Text { get; set; }
}
