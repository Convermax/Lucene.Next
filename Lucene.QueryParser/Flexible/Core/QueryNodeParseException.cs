using Lucene.QueryParsers.Flexible.Core.Messages;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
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
/// This should be thrown when an exception happens during the query parsing from string to the query
/// node tree.
/// </summary>
/// <seealso cref="QueryNodeException"/>
/// <seealso cref="ISyntaxParser"/>
/// <seealso cref="IQueryNode"/>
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

    public virtual void SetNonLocalizedMessage(IMessage message)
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
