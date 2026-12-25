using Lucene.QueryParsers.Flexible.Core.Parser;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

public interface IValueQueryNode : IQueryNode
{
    ICharSequence GetTermEscaped(IEscapeQuerySyntax escaper);
}

public interface IValueQueryNode<T> : IValueQueryNode
{
    void SetValue(T value);
    T Value { get; }
}
