using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Messages;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;

namespace Lucene.QueryParsers.Flexible.Core;

/// <summary>
/// <para>
/// This exception should be thrown if something wrong happens when dealing with <see cref="IQueryNode"/>s.
/// </para>
/// <para>
/// It also supports NLS messages.
/// </para>
/// </summary>
/// <seealso cref="IMessage"/>
/// <seealso cref="NLS"/>
/// <seealso cref="INLSException"/>
/// <seealso cref="IQueryNode"/>
public class QueryNodeException : Exception, INLSException
{
    protected IMessage message = new MessageImpl(QueryParserMessages.EMPTY_MESSAGE);
    public QueryNodeException(IMessage message) : base(message.GetKey())
    {
        this.message = message;
    }

    public QueryNodeException(Exception throwable) : base(throwable)
    {
    }

    public QueryNodeException(IMessage message, Exception throwable) : base(message.GetKey(), throwable)
    {
        this.message = message;
    }

    public virtual IMessage GetMessageObject()
    {
        return this.message;
    }

    public virtual string GetMessage()
    {
        return GetLocalizedMessage();
    }

    public virtual string GetLocalizedMessage()
    {
        return GetLocalizedMessage(Locale.GetDefault());
    }

    public virtual string GetLocalizedMessage(Locale locale)
    {
        return this.message.GetLocalizedMessage(locale);
    }

    public override string ToString()
    {
        return this.message.GetKey() + ": " + GetLocalizedMessage();
    }
}
