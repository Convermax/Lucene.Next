using Lucene.Queryparser.Flexible.Core.Messages;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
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

public class QueryNodeParseException : QueryNodeException
{
    private ICharSequence query;
    private int beginColumn = -1;
    private int beginLine = -1;
    private string errorToken = "";
    public QueryNodeParseException(Message message) : base(message)
    {
    }

    public QueryNodeParseException(Exception throwable) : base(throwable)
    {
    }

    public QueryNodeParseException(Message message, Exception throwable) : base(message, throwable)
    {
    }

    public virtual void SetQuery(ICharSequence query)
    {
        this.query = query;
        this.message = new MessageImpl(QueryParserMessages.INVALID_SYNTAX_CANNOT_PARSE, query, "");
    }

    public virtual ICharSequence GetQuery()
    {
        return this.query;
    }

    /// <summary>
    /// </summary>
    /// <param name = "errorToken">the errorToken in the query</param>
    protected virtual void SetErrorToken(string errorToken)
    {
        this.errorToken = errorToken;
    }

    public virtual string GetErrorToken()
    {
        return this.errorToken;
    }

    public virtual void SetNonLocalizedMessage(Message message)
    {
        this.message = message;
    }

    /// <summary>
    /// For EndOfLine and EndOfFile ("&lt;EOF&gt;") parsing problems the last char in the string is
    /// returned For the case where the parser is not able to figure out the line and column number -1
    /// will be returned
    /// </summary>
    /// <returns>line where the problem was found</returns>
    public virtual int GetBeginLine()
    {
        return this.beginLine;
    }

    /// <summary>
    /// For EndOfLine and EndOfFile ("&lt;EOF&gt;") parsing problems the last char in the string is
    /// returned For the case where the parser is not able to figure out the line and column number -1
    /// will be returned
    /// </summary>
    /// <returns>column of the first char where the problem was found</returns>
    public virtual int GetBeginColumn()
    {
        return this.beginColumn;
    }

    /// <summary>
    /// </summary>
    /// <param name = "beginLine">the beginLine to set</param>
    protected virtual void SetBeginLine(int beginLine)
    {
        this.beginLine = beginLine;
    }

    /// <summary>
    /// </summary>
    /// <param name = "beginColumn">the beginColumn to set</param>
    protected virtual void SetBeginColumn(int beginColumn)
    {
        this.beginColumn = beginColumn;
    }
}
