namespace Lucene.QueryParsers.Flexible.Core.Nodes;

public interface IRangeQueryNode : IFieldableNode
{
    bool IsLowerInclusive { get; }
    bool IsUpperInclusive { get; }
}

public interface IRangeQueryNode<T> : IRangeQueryNode
{
    T LowerBound { get; }
    T UpperBound { get; }
}
