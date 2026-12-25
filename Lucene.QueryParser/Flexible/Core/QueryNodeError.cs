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
/// Error class with NLS support
/// </summary>
/// <remarks>
/// <para>See <c>Lucene.QueryParsers.Flexible.Messages.NLS</c></para>
/// <para>See <c>Lucene.QueryParsers.Flexible.Messages.Message</c></para>
/// </remarks>
public class QueryNodeError : Exception, INLSException
{
    private IMessage message;
    /// <summary>
    /// </summary>
    /// <param name = "message">- NLS Message Object</param>
    public QueryNodeError(IMessage message) : base(message.GetKey())
    {
        this.message = message;
    }

    /// <summary>
    /// </summary>
    /// <param name="throwable">see <see cref="Exception"/></param>
    public QueryNodeError(Exception throwable) : base(throwable)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "message">- NLS Message Object</param>
    /// <param name="throwable">see <see cref="Exception"/></param>
    public QueryNodeError(IMessage message, Exception throwable) : base(message.GetKey(), throwable)
    {
        this.message = message;
    }

    /*
     * (non-Javadoc)
     *
     * @see org.apache.lucene.messages.NLSException#getMessageObject()
     */
    public virtual IMessage GetMessageObject()
    {
        return this.message;
    }
}
