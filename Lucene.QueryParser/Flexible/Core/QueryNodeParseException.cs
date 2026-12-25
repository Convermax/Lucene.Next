using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Messages;

namespace Lucene.QueryParsers.Flexible.Core;

public class QueryNodeParseException : QueryNodeException
{
    private ICharSequence query;
    private int beginColumn = -1;
    private int beginLine = -1;
    private string errorToken = "";

    public QueryNodeParseException(IMessage message) : base(message)
    {
    }

    public QueryNodeParseException(Exception throwable) : base(throwable)
    {
    }

    public QueryNodeParseException(IMessage message, Exception throwable) : base(message, throwable)
    {
    }

    public virtual ICharSequence Query
    {
        get => this.query;
        set
        {
            this.query = value;
            this.message = new MessageImpl(QueryParserMessages.InvalidSyntaxCannotParse, value, "");
        }
    }

    public virtual string ErrorToken
    {
        get => this.errorToken;
        protected set => this.errorToken = value;
    }

    public virtual void SetNonLocalizedMessage(IMessage message)
    {
        this.message = message;
    }

    public virtual int BeginLine
    {
        get => this.beginLine;
        protected set => this.beginLine = value;
    }

    public virtual int BeginColumn
    {
        get => this.beginColumn;
        protected set => this.beginColumn = value;
    }
}
