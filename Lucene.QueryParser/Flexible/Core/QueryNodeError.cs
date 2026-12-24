using Lucene.Queryparser.Flexible.Messages;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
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
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Queryparser.Flexible.Core;

public class QueryNodeError : Exception, NLSException
{
    private Message message;
    /// <summary>
    /// </summary>
    /// <param name = "message">- NLS Message Object</param>
    public QueryNodeError(Message message) : base(message.GetKey())
    {
        this.message = message;
    }

    /// <summary>
    /// </summary>
    /// <param name = "throwable">- @see java.lang.Error</param>
    public QueryNodeError(Exception throwable) : base(throwable)
    {
    }

    /// <summary>
    /// </summary>
    /// <param name = "message">- NLS Message Object</param>
    /// <param name = "throwable">- @see java.lang.Error</param>
    public QueryNodeError(Message message, Exception throwable) : base(message.GetKey(), throwable)
    {
        this.message = message;
    }

    /*
     * (non-Javadoc)
     *
     * @see org.apache.lucene.messages.NLSException#getMessageObject()
     */
    public virtual Message GetMessageObject()
    {
        return this.message;
    }
}
