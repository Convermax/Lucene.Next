namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// Interface for a node that has text as a <see cref="string"/>
/// </summary>
public interface ITextableQueryNode
{
    string Text { get; set; }
}
