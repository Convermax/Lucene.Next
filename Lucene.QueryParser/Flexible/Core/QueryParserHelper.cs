using Lucene.QueryParsers.Flexible.Core.Builders;
using Lucene.QueryParsers.Flexible.Core.Config;
using Lucene.QueryParsers.Flexible.Core.Nodes;
using Lucene.QueryParsers.Flexible.Core.Parser;
using Lucene.QueryParsers.Flexible.Core.Processors;

namespace Lucene.QueryParsers.Flexible.Core;

public class QueryParserHelper
{
    private IQueryNodeProcessor processor;
    private ISyntaxParser syntaxParser;
    private IQueryBuilder builder;
    private QueryConfigHandler config;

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

    public virtual IQueryNodeProcessor QueryNodeProcessor
    {
        get => processor;
        set
        {
            this.processor = value;
            this.processor.QueryConfigHandler = QueryConfigHandler;
        }
    }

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

    public virtual object Parse(string query, string defaultField)
    {
        IQueryNode queryTree = SyntaxParser.Parse(query == null ? null : CharBuffer.Wrap(query), defaultField == null ? null : CharBuffer.Wrap(defaultField));
        IQueryNodeProcessor processor = QueryNodeProcessor;
        if (processor != null)
        {
            queryTree = processor.Process(queryTree);
        }

        return QueryBuilder.Build(queryTree);
    }
}
