using System.Xml;
using Lucene.Analysis;
using Lucene.Queries.Spans;
using Lucene.QueryParsers.Classic;
using Lucene.QueryParsers.Xml.Builders;
using Lucene.Search;

namespace Lucene.QueryParsers.Xml;

/// <summary>
/// Assembles a QueryBuilder which uses only core Lucene Query objects.
/// </summary>
public class CoreParser : ISpanQueryBuilder
{
    protected string defaultField;
    protected Analyzer analyzer;
    protected QueryParser parser;
    protected QueryBuilderFactory queryFactory;
    protected readonly SpanQueryBuilderFactory spanFactory;

    public CoreParser(Analyzer analyzer, QueryParser parser) : this(null, analyzer, parser)
    {
    }

    public CoreParser(string defaultField, Analyzer analyzer) : this(defaultField, analyzer, null)
    {
    }

    protected CoreParser(string defaultField, Analyzer analyzer, QueryParser parser)
    {
        this.defaultField = defaultField;
        this.analyzer = analyzer;
        this.parser = parser;
        queryFactory = new QueryBuilderFactory();
        spanFactory = new SpanQueryBuilderFactory();
        queryFactory.AddBuilder("TermQuery", new TermQueryBuilder());
        queryFactory.AddBuilder("TermsQuery", new TermsQueryBuilder(analyzer));
        queryFactory.AddBuilder("MatchAllDocsQuery", new MatchAllDocsQueryBuilder());
        queryFactory.AddBuilder("BooleanQuery", new BooleanQueryBuilder(queryFactory));
        queryFactory.AddBuilder("PointRangeQuery", new PointRangeQueryBuilder());
        queryFactory.AddBuilder("RangeQuery", new RangeQueryBuilder());
        queryFactory.AddBuilder("DisjunctionMaxQuery", new DisjunctionMaxQueryBuilder(queryFactory));
        if (parser != null)
        {
            queryFactory.AddBuilder("UserQuery", new UserInputQueryBuilder(parser));
        }
        else
        {
            queryFactory.AddBuilder("UserQuery", new UserInputQueryBuilder(defaultField, analyzer));
        }

        queryFactory.AddBuilder("ConstantScoreQuery", new ConstantScoreQueryBuilder(queryFactory));
        SpanNearBuilder snb = new SpanNearBuilder(spanFactory);
        spanFactory.AddBuilder("SpanNear", snb);
        queryFactory.AddBuilder("SpanNear", snb);
        BoostingTermBuilder btb = new BoostingTermBuilder();
        spanFactory.AddBuilder("BoostingTermQuery", btb);
        queryFactory.AddBuilder("BoostingTermQuery", btb);
        SpanTermBuilder snt = new SpanTermBuilder();
        spanFactory.AddBuilder("SpanTerm", snt);
        queryFactory.AddBuilder("SpanTerm", snt);
        SpanOrBuilder sot = new SpanOrBuilder(spanFactory);
        spanFactory.AddBuilder("SpanOr", sot);
        queryFactory.AddBuilder("SpanOr", sot);
        SpanOrTermsBuilder sots = new SpanOrTermsBuilder(analyzer);
        spanFactory.AddBuilder("SpanOrTerms", sots);
        queryFactory.AddBuilder("SpanOrTerms", sots);
        SpanFirstBuilder sft = new SpanFirstBuilder(spanFactory);
        spanFactory.AddBuilder("SpanFirst", sft);
        queryFactory.AddBuilder("SpanFirst", sft);
        SpanPositionRangeBuilder sprt = new SpanPositionRangeBuilder(spanFactory);
        spanFactory.AddBuilder("SpanPositionRange", sprt);
        queryFactory.AddBuilder("SpanPositionRange", sprt);
        SpanNotBuilder snot = new SpanNotBuilder(spanFactory);
        spanFactory.AddBuilder("SpanNot", snot);
        queryFactory.AddBuilder("SpanNot", snot);
    }

    /// <summary>
    /// Parses the given stream as XML and returns a <see cref="Query"/>. DTDs and external entities are prohibited by default.
    /// </summary>
    public virtual Query Parse(Stream xmlStream)
    {
        return GetQuery(ParseXML(xmlStream).DocumentElement);
    }

    internal virtual SpanQuery ParseAsSpanQuery(Stream xmlStream)
    {
        return GetSpanQuery(ParseXML(xmlStream).DocumentElement);
    }

    public virtual void AddQueryBuilder(string nodeName, IQueryBuilder builder)
    {
        queryFactory.AddBuilder(nodeName, builder);
    }

    public virtual void AddSpanBuilder(string nodeName, ISpanQueryBuilder builder)
    {
        spanFactory.AddBuilder(nodeName, builder);
    }

    public virtual void AddSpanQueryBuilder(string nodeName, ISpanQueryBuilder builder)
    {
        queryFactory.AddBuilder(nodeName, builder);
        spanFactory.AddBuilder(nodeName, builder);
    }

    protected virtual XmlReaderSettings CreateXmlReaderSettings()
    {
        return new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
        };
    }

    private XmlDocument ParseXML(Stream xmlFile)
    {
        XmlDocument doc = new XmlDocument
        {
            XmlResolver = null,
        };
        try
        {
            using XmlReader reader = XmlReader.Create(xmlFile, CreateXmlReaderSettings());
            doc.Load(reader);
            return doc;
        }
        catch (Exception se)
        {
            throw new ParserException("Error parsing XML stream: " + se, se);
        }
    }

    public virtual Query GetQuery(XmlElement e)
    {
        return queryFactory.GetQuery(e);
    }

    public virtual SpanQuery GetSpanQuery(XmlElement e)
    {
        return spanFactory.GetSpanQuery(e);
    }
}
