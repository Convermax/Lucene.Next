using System.Globalization;
using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Messages;

namespace Lucene.QueryParsers.Flexible.Core;

public class QueryNodeException : Exception, INLSException
{
    protected IMessage message = new MessageImpl(QueryParserMessages.EmptyMessage);

    public QueryNodeException(IMessage message) : base(message.Key)
    {
        this.message = message;
    }

    public QueryNodeException(Exception throwable) : base(throwable?.Message, throwable)
    {
    }

    public QueryNodeException(IMessage message, Exception throwable) : base(message.Key, throwable)
    {
        this.message = message;
    }

    public virtual IMessage MessageObject => this.message;

    public override string Message => LocalizedMessage;

    public virtual string LocalizedMessage => GetLocalizedMessage(CultureInfo.CurrentCulture);

    public virtual string GetLocalizedMessage(CultureInfo locale)
    {
        return this.message.GetLocalizedMessage(locale);
    }

    public override string ToString()
    {
        return this.message.Key + ": " + LocalizedMessage;
    }
}
