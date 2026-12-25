namespace Lucene.QueryParsers.Flexible.Core.Nodes;

public interface IFieldValuePairQueryNode : IFieldableNode, IValueQueryNode
{
}

public interface IFieldValuePairQueryNode<T> : IFieldValuePairQueryNode, IValueQueryNode<T>
{
}
