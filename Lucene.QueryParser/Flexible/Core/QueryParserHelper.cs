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
            processor.QueryConfigHandler = queryConfigHandler;
        }
    }

    /// <summary>
    /// Gets or sets the processor that will be used to process the query node tree. If there is any <see cref="QueryConfigHandler"/> returned by <see cref="QueryConfigHandler"/>, it will be set on the
    /// processor. The argument can be <c>null</c>, which means that no processor will be used to
    /// process the query node tree.
    /// </summary>
    /// <value>The processor that will be used to process the query node tree, this argument
    /// can be <c>null</c></value>
    /// <seealso cref="IQueryNodeProcessor"/>
    public virtual IQueryNodeProcessor QueryNodeProcessor
    {
        get => processor;
        set
        {
            this.processor = value;
            this.processor.QueryConfigHandler = QueryConfigHandler;
        }
    }

    /// <summary>
    /// Gets or sets the query configuration handler that will be used during query processing. It can be
    /// <c>null</c>. It's also set to the processor returned by <see cref="QueryNodeProcessor"/>.
    /// </summary>
    /// <value>The query configuration handler used during query processing, it can be <c>null</c></value>
    public virtual QueryConfigHandler QueryConfigHandler
    {
        get => config;
        set
        {
            this.config = value;
            IQueryNodeProcessor processor = QueryNodeProcessor;
            if (processor != null)
            {
                processor.QueryConfigHandler = value;
            }
        }
    }

    /// <summary>
    /// The query builder that will be used to build an object from the query node tree. It cannot be
    /// <c>null</c>.
    /// </summary>
    /// <value>The query builder used to build something from the query node tree</value>
    /// <seealso cref="IQueryBuilder"/>
    public virtual IQueryBuilder QueryBuilder
    {
        get => this.builder;
        set
        {
            if (value == null)
            {
                throw new ArgumentException("queryBuilder should not be null!");
            }

            this.builder = value;
        }
    }

    /// <summary>
    /// Gets or sets the text parser that will be used to parse the query string, it cannot be <c>null</c>.
    /// </summary>
    /// <value>The text parser that will be used to parse the query string</value>
    /// <seealso cref="ISyntaxParser"/>
    public virtual ISyntaxParser SyntaxParser
    {
        get => this.syntaxParser;
        set
        {
            if (value == null)
            {
                throw new ArgumentException("textParser should not be null!");
            }

            this.syntaxParser = value;
        }
    }

    /// <summary>
    /// Parses a query string to an object, usually some query object.<br/>
    /// <br/>
    /// In this method the three phases are executed: <br/>
    /// <br/>
    ///          1st - the query string is parsed using the text parser returned
    /// by <see cref="SyntaxParser"/>, the result is a query node tree <br/>
    /// <br/>
    ///          2nd - the query node tree is processed by the processor returned
    /// by <see cref="QueryNodeProcessor"/> <br/>
    /// <br/>
    ///          3th - a object is built from the query node tree using the
    /// builder returned by <see cref="QueryBuilder"/>
    /// </summary>
    /// <param name="query">the query string</param>
    /// <param name="defaultField">the default field used by the text parser</param>
    /// <returns>the object built from the query</returns>
    /// <exception cref="QueryNodeException">if something wrong happens along the three phases</exception>
    public virtual object Parse(string query, string defaultField)
    {
        IQueryNode queryTree = SyntaxParser.Parse(query, defaultField);
        IQueryNodeProcessor processor = QueryNodeProcessor;
        if (processor != null)
        {
            queryTree = processor.Process(queryTree);
        }

        return QueryBuilder.Build(queryTree);
    }
}
