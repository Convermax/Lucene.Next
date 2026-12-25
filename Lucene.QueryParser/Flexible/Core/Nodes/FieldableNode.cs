namespace Lucene.QueryParsers.Flexible.Core.Nodes;

public interface IFieldableNode : IQueryNode
{
    ICharSequence Field { get; }
    void SetField(ICharSequence fieldName);
}
