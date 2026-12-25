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
    protected IMessage message = new MessageImpl(QueryParserMessages.EmptyMessage);
    public QueryNodeException(IMessage message) : base(message.Key)
    {
        this.message = message;
    }

    public QueryNodeException(Exception throwable) : base(throwable)
    {
    }

    public QueryNodeException(IMessage message, Exception throwable) : base(message.Key, throwable)
    {
        this.message = message;
    }

    public virtual IMessage MessageObject => this.message;

    public virtual string Message => LocalizedMessage;

    public virtual string LocalizedMessage => GetLocalizedMessage(Locale.Default);

    public virtual string GetLocalizedMessage(Locale locale)
    {
        return this.message.GetLocalizedMessage(locale);
    }

    public override string ToString()
    {
        return this.message.Key + ": " + LocalizedMessage;
    }
}
