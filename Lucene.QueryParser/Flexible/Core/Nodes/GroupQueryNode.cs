using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Messages;

namespace Lucene.QueryParsers.Flexible.Core.Nodes;

/// <summary>
/// <para>
/// A <see cref="GroupQueryNode"/> represents a location where the original user typed real parenthesis on
/// the query string. This class is useful for queries like: a) a AND b OR c b) ( a AND b) OR c
/// </para>
/// <para>
/// Parenthesis might be used to define the boolean operation precedence.
/// </para>
/// </summary>
public class GroupQueryNode : QueryNodeImpl
{
    /// <summary>
    /// This QueryNode is used to identify parenthesis on the original query string
    /// </summary>
    public GroupQueryNode(IQueryNode query)
    {
        if (query == null)
        {
            throw new QueryNodeError(new MessageImpl(QueryParserMessages.ParameterValueNotSupported, "query", "null"));
        }

        Allocate();
        IsLeaf = false;
        Add(query);
    }

    public virtual IQueryNode Child
    {
        get => GetChildren()[0];
        set
        {
            IList<IQueryNode> list = new List<IQueryNode>();
            list.Add(value);
            this.Set(list);
        }
    }

    public override string ToString()
    {
        return "<group>" + "\n" + Child.ToString() + "\n</group>";
    }

    public override ICharSequence ToQueryString(IEscapeQuerySyntax escapeSyntaxParser)
    {
        if (Child == null)
            return CharBuffer.Wrap("");
        return CharBuffer.Wrap("( " + Child.ToQueryString(escapeSyntaxParser) + " )");
    }

    public override IQueryNode CloneTree()
    {
        return base.CloneTree();
    }
}
