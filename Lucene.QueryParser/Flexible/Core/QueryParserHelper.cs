using Lucene.Queryparser.Flexible.Core.Builders;
using Lucene.Queryparser.Flexible.Core.Config;
using Lucene.Queryparser.Flexible.Core.Nodes;
using Lucene.Queryparser.Flexible.Core.Parser;
using Lucene.Queryparser.Flexible.Core.Processors;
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

public class QueryParserHelper
{
    private QueryNodeProcessor processor;
    private SyntaxParser syntaxParser;
    private QueryBuilder builder;
    private QueryConfigHandler config;
    /// <summary>
    /// Creates a query parser helper object using the specified configuration, text parser, processor
    /// and builder.
    /// </summary>
    /// <param name = "queryConfigHandler">the query configuration handler that will be initially set to this
    ///     helper</param>
    /// <param name = "syntaxParser">the text parser that will be initially set to this helper</param>
    /// <param name = "processor">the query processor that will be initially set to this helper</param>
    /// <param name = "builder">the query builder that will be initially set to this helper</param>
    /// <remarks>
    /// @seeQueryNodeProcessor
    /// @seeSyntaxParser
    /// @seeQueryBuilder
    /// @seeQueryConfigHandler
    /// </remarks>
    public QueryParserHelper(QueryConfigHandler queryConfigHandler, SyntaxParser syntaxParser, QueryNodeProcessor processor, QueryBuilder builder)
    {
        this.syntaxParser = syntaxParser;
        this.config = queryConfigHandler;
        this.processor = processor;
        this.builder = builder;
        if (processor != null)
        {
            processor.SetQueryConfigHandler(queryConfigHandler);
        }
    }

    /// <summary>
    /// Returns the processor object used to process the query node tree, it returns <code>null</code>
    /// if no processor is used.
    /// </summary>
    /// <returns>the actual processor used to process the query node tree, <code>null</code> if no
    ///     processor is used</returns>
    /// <remarks>
    /// @seeQueryNodeProcessor
    /// @see#setQueryNodeProcessor(QueryNodeProcessor)
    /// </remarks>
    public virtual QueryNodeProcessor GetQueryNodeProcessor()
    {
        return processor;
    }

    /// <summary>
    /// Sets the processor that will be used to process the query node tree. If there is any {@link
    /// QueryConfigHandler} returned by {@link #getQueryConfigHandler()}, it will be set on the
    /// processor. The argument can be <code>null</code>, which means that no processor will be used to
    /// process the query node tree.
    /// </summary>
    /// <param name = "processor">the processor that will be used to process the query node tree, this argument
    ///     can be <code>null</code></param>
    /// <remarks>
    /// @see#getQueryNodeProcessor()
    /// @seeQueryNodeProcessor
    /// </remarks>
    public virtual void SetQueryNodeProcessor(QueryNodeProcessor processor)
    {
        this.processor = processor;
        this.processor.SetQueryConfigHandler(GetQueryConfigHandler());
    }

    /// <summary>
    /// Sets the text parser that will be used to parse the query string, it cannot be <code>null
    /// </code>.
    /// </summary>
    /// <param name = "syntaxParser">the text parser that will be used to parse the query string</param>
    /// <remarks>
    /// @see#getSyntaxParser()
    /// @seeSyntaxParser
    /// </remarks>
    public virtual void SetSyntaxParser(SyntaxParser syntaxParser)
    {
        if (syntaxParser == null)
        {
            throw new ArgumentException("textParser should not be null!");
        }

        this.syntaxParser = syntaxParser;
    }

    /// <summary>
    /// The query builder that will be used to build an object from the query node tree. It cannot be
    /// <code>null</code>.
    /// </summary>
    /// <param name = "queryBuilder">the query builder used to build something from the query node tree</param>
    /// <remarks>
    /// @see#getQueryBuilder()
    /// @seeQueryBuilder
    /// </remarks>
    public virtual void SetQueryBuilder(QueryBuilder queryBuilder)
    {
        if (queryBuilder == null)
        {
            throw new ArgumentException("queryBuilder should not be null!");
        }

        this.builder = queryBuilder;
    }

    /// <summary>
    /// Returns the query configuration handler, which is used during the query node tree processing.
    /// It can be <code>null</code>.
    /// </summary>
    /// <returns>the query configuration handler used on the query processing, <code>null</code> if not
    ///     query configuration handler is defined</returns>
    /// <remarks>
    /// @seeQueryConfigHandler
    /// @see#setQueryConfigHandler(QueryConfigHandler)
    /// </remarks>
    public virtual QueryConfigHandler GetQueryConfigHandler()
    {
        return config;
    }

    /// <summary>
    /// Returns the query builder used to build a object from the query node tree. The object produced
    /// by this builder is returned by {@link #parse(String, String)}.
    /// </summary>
    /// <returns>the query builder</returns>
    /// <remarks>
    /// @see#setQueryBuilder(QueryBuilder)
    /// @seeQueryBuilder
    /// </remarks>
    public virtual QueryBuilder GetQueryBuilder()
    {
        return this.builder;
    }

    /// <summary>
    /// Returns the text parser used to build a query node tree from a query string. The default text
    /// parser instance returned by this method is a {@link SyntaxParser}.
    /// </summary>
    /// <returns>the text parse used to build query node trees.</returns>
    /// <remarks>
    /// @seeSyntaxParser
    /// @see#setSyntaxParser(SyntaxParser)
    /// </remarks>
    public virtual SyntaxParser GetSyntaxParser()
    {
        return this.syntaxParser;
    }

    /// <summary>
    /// Sets the query configuration handler that will be used during query processing. It can be
    /// <code>null</code>. It's also set to the processor returned by {@link #getQueryNodeProcessor()}.
    /// </summary>
    /// <param name = "config">the query configuration handler used during query processing, it can be <code>
    ///     null</code></param>
    /// <remarks>
    /// @see#getQueryConfigHandler()
    /// @seeQueryConfigHandler
    /// </remarks>
    public virtual void SetQueryConfigHandler(QueryConfigHandler config)
    {
        this.config = config;
        QueryNodeProcessor processor = GetQueryNodeProcessor();
        if (processor != null)
        {
            processor.SetQueryConfigHandler(config);
        }
    }

    /// <summary>
    /// Parses a query string to an object, usually some query object.<br>
    /// <br>
    /// In this method the three phases are executed: <br>
    /// <br>
    /// &nbsp; &nbsp; &nbsp; &nbsp; &nbsp;1st - the query string is parsed using the text parser returned
    /// by {@link #getSyntaxParser()}, the result is a query node tree <br>
    /// <br>
    /// &nbsp; &nbsp; &nbsp; &nbsp; &nbsp;2nd - the query node tree is processed by the processor returned
    /// by {@link #getQueryNodeProcessor()} <br>
    /// <br>
    /// &nbsp; &nbsp; &nbsp; &nbsp; &nbsp;3th - a object is built from the query node tree using the
    /// builder returned by {@link #getQueryBuilder()}
    /// </summary>
    /// <param name = "query">the query string</param>
    /// <param name = "defaultField">the default field used by the text parser</param>
    /// <returns>the object built from the query</returns>
    /// <exception cref = "QueryNodeException">if something wrong happens along the three phases</exception>
    public virtual object Parse(string query, string defaultField)
    {
        QueryNode queryTree = GetSyntaxParser().Parse(query, defaultField);
        QueryNodeProcessor processor = GetQueryNodeProcessor();
        if (processor != null)
        {
            queryTree = processor.Process(queryTree);
        }

        return GetQueryBuilder().Build(queryTree);
    }
}
