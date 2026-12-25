using Lucene.QueryParsers.Flexible.Core.Parser;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

public interface IQueryNode
{
    ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser);
    string ToString();
    IList<IQueryNode> GetChildren();
    bool IsLeaf { get; }
    bool ContainsTag(string tagName);
    object GetTag(string tagName);
    IQueryNode Parent { get; }
    IQueryNode CloneTree();
    void Add(IQueryNode child);
    void Add(IList<IQueryNode> children);
    void Set(IList<IQueryNode> children);
    void SetTag(string tagName, object value);
    void UnsetTag(string tagName);
    IDictionary<string, object> TagMap { get; }
    void RemoveFromParent();
    void RemoveChildren(IQueryNode childNode);
}
