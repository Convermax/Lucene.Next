using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Processors;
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
/// This class is a helper for the query parser framework, it does all the three query parser phrases
/// at once: text parsing, query processing and query building.
/// </para>
/// <para>
/// It contains methods that allows the user to change the implementation used on the three
/// phases.
/// </para>
/// </summary>
/// <seealso cref="IQueryNodeProcessor"/>
/// <seealso cref="ISyntaxParser"/>
/// <seealso cref="IQueryBuilder"/>
/// <seealso cref="QueryConfigHandler"/>
public class QueryParserHelper
{
    private IQueryNodeProcessor processor;
    private ISyntaxParser syntaxParser;
    private IQueryBuilder builder;
    private QueryConfigHandler config;
    /// <summary>
    /// Creates a query parser helper object using the specified configuration, text parser, processor
    /// and builder.
    /// </summary>
    /// <param name="queryConfigHandler">the query configuration handler that will be initially set to this
    ///     helper</param>
    /// <param name="syntaxParser">the text parser that will be initially set to this helper</param>
    /// <param name="processor">the query processor that will be initially set to this helper</param>
    /// <param name="builder">the query builder that will be initially set to this helper</param>
    /// <seealso cref="IQueryNodeProcessor"/>
    /// <seealso cref="ISyntaxParser"/>
    /// <seealso cref="IQueryBuilder"/>
    /// <seealso cref="QueryConfigHandler"/>
    public QueryParserHelper(QueryConfigHandler queryConfigHandler, ISyntaxParser syntaxParser, IQueryNodeProcessor processor, IQueryBuilder builder)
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
    /// Returns the processor object used to process the query node tree, it returns <c>null</c>
    /// if no processor is used.
    /// </summary>
    /// <returns>the actual processor used to process the query node tree, <c>null</c> if no
    ///     processor is used</returns>
    /// <seealso cref="IQueryNodeProcessor"/>
    /// <seealso cref="SetQueryNodeProcessor(IQueryNodeProcessor)"/>
    public virtual IQueryNodeProcessor GetQueryNodeProcessor()
    {
        return processor;
    }

    /// <summary>
    /// Sets the processor that will be used to process the query node tree. If there is any <see cref="QueryConfigHandler"/> returned by <see cref="GetQueryConfigHandler()"/>, it will be set on the
    /// processor. The argument can be <c>null</c>, which means that no processor will be used to
    /// process the query node tree.
    /// </summary>
    /// <param name="processor">the processor that will be used to process the query node tree, this argument
    ///     can be <c>null</c></param>
    /// <seealso cref="GetQueryNodeProcessor()"/>
    /// <seealso cref="IQueryNodeProcessor"/>
    public virtual void SetQueryNodeProcessor(IQueryNodeProcessor processor)
    {
        this.processor = processor;
        this.processor.SetQueryConfigHandler(GetQueryConfigHandler());
    }

    /// <summary>
    /// Sets the text parser that will be used to parse the query string, it cannot be <c>null</c>.
    /// </summary>
    /// <param name="syntaxParser">the text parser that will be used to parse the query string</param>
    /// <seealso cref="GetSyntaxParser()"/>
    /// <seealso cref="ISyntaxParser"/>
    public virtual void SetSyntaxParser(ISyntaxParser syntaxParser)
    {
        if (syntaxParser == null)
        {
            throw new ArgumentException("textParser should not be null!");
        }

        this.syntaxParser = syntaxParser;
    }

    /// <summary>
    /// The query builder that will be used to build an object from the query node tree. It cannot be
    /// <c>null</c>.
    /// </summary>
    /// <param name="queryBuilder">the query builder used to build something from the query node tree</param>
    /// <seealso cref="GetQueryBuilder()"/>
    /// <seealso cref="IQueryBuilder"/>
    public virtual void SetQueryBuilder(IQueryBuilder queryBuilder)
    {
        if (queryBuilder == null)
        {
            throw new ArgumentException("queryBuilder should not be null!");
        }

        this.builder = queryBuilder;
    }

    /// <summary>
    /// Returns the query configuration handler, which is used during the query node tree processing.
    /// It can be <c>null</c>.
    /// </summary>
    /// <returns>the query configuration handler used on the query processing, <c>null</c> if not
    ///     query configuration handler is defined</returns>
    /// <seealso cref="QueryConfigHandler"/>
    /// <seealso cref="SetQueryConfigHandler(QueryConfigHandler)"/>
    public virtual QueryConfigHandler GetQueryConfigHandler()
    {
        return config;
    }

    /// <summary>
    /// Returns the query builder used to build a object from the query node tree. The object produced
    /// by this builder is returned by <see cref="Parse(string, string)"/>.
    /// </summary>
    /// <returns>the query builder</returns>
    /// <seealso cref="SetQueryBuilder(IQueryBuilder)"/>
    /// <seealso cref="IQueryBuilder"/>
    public virtual IQueryBuilder GetQueryBuilder()
    {
        return this.builder;
    }

    /// <summary>
    /// Returns the text parser used to build a query node tree from a query string. The default text
    /// parser instance returned by this method is a <see cref="ISyntaxParser"/>.
    /// </summary>
    /// <returns>the text parse used to build query node trees.</returns>
    /// <seealso cref="ISyntaxParser"/>
    /// <seealso cref="SetSyntaxParser(ISyntaxParser)"/>
    public virtual ISyntaxParser GetSyntaxParser()
    {
        return this.syntaxParser;
    }

    /// <summary>
    /// Sets the query configuration handler that will be used during query processing. It can be
    /// <c>null</c>. It's also set to the processor returned by <see cref="GetQueryNodeProcessor()"/>.
    /// </summary>
    /// <param name="config">the query configuration handler used during query processing, it can be <c>null</c></param>
    /// <seealso cref="GetQueryConfigHandler()"/>
    /// <seealso cref="QueryConfigHandler"/>
    public virtual void SetQueryConfigHandler(QueryConfigHandler config)
    {
        this.config = config;
        IQueryNodeProcessor processor = GetQueryNodeProcessor();
        if (processor != null)
        {
            processor.SetQueryConfigHandler(config);
        }
    }

    /// <summary>
    /// Parses a query string to an object, usually some query object.<br/>
    /// <br/>
    /// In this method the three phases are executed: <br/>
    /// <br/>
    ///          1st - the query string is parsed using the text parser returned
    /// by <see cref="GetSyntaxParser()"/>, the result is a query node tree <br/>
    /// <br/>
    ///          2nd - the query node tree is processed by the processor returned
    /// by <see cref="GetQueryNodeProcessor()"/> <br/>
    /// <br/>
    ///          3th - a object is built from the query node tree using the
    /// builder returned by <see cref="GetQueryBuilder()"/>
    /// </summary>
    /// <param name="query">the query string</param>
    /// <param name="defaultField">the default field used by the text parser</param>
    /// <returns>the object built from the query</returns>
    /// <exception cref="QueryNodeException">if something wrong happens along the three phases</exception>
    public virtual object Parse(string query, string defaultField)
    {
        IQueryNode queryTree = GetSyntaxParser().Parse(query, defaultField);
        IQueryNodeProcessor processor = GetQueryNodeProcessor();
        if (processor != null)
        {
            queryTree = processor.Process(queryTree);
        }

        return GetQueryBuilder().Build(queryTree);
    }
}
