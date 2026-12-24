using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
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

public class QueryNodeException : Exception, NLSException
{
    protected Message message = new MessageImpl(QueryParserMessages.EMPTY_MESSAGE);
    public QueryNodeException(Message message) : base(message.GetKey())
    {
        this.message = message;
    }

    public QueryNodeException(Exception throwable) : base(throwable)
    {
    }

    public QueryNodeException(Message message, Exception throwable) : base(message.GetKey(), throwable)
    {
        this.message = message;
    }

    public virtual Message GetMessageObject()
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
