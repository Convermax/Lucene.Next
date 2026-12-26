namespace Lucene.QueryParsers.Flexible.Core.Nodes;

public interface IFieldableNode : IQueryNode
{
    string Field { get; }
    void SetField(string fieldName);
}
