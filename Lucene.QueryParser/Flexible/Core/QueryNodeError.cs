using Lucene.QueryParsers.Flexible.Messages;

namespace Lucene.QueryParsers.Flexible.Core;

public class QueryNodeError : Exception, INLSException
{
    private readonly IMessage message;

    public QueryNodeError(IMessage message) : base(message.Key)
    {
        this.message = message;
    }

    public QueryNodeError(Exception throwable) : base(throwable?.Message, throwable)
    {
    }

    public QueryNodeError(IMessage message, Exception throwable) : base(message.Key, throwable)
    {
        this.message = message;
    }

    public virtual IMessage MessageObject => this.message;
}
