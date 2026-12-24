using Javax.Xml;
using Javax.Xml.Parsers;
using Lucene.Analysis;
using Lucene.Queries.Spans;
using Lucene.Queryparser.Classic;
using Lucene.Queryparser.Xml.Builders;
using Lucene.Search;
using Org.W3c.Dom;
using Org.Xml.Sax;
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

namespace Lucene.Queryparser.Xml;

public class CoreParser : SpanQueryBuilder
{
    protected string defaultField;
    protected Analyzer analyzer;
    protected QueryParser parser;
    protected QueryBuilderFactory queryFactory;
    protected readonly SpanQueryBuilderFactory spanFactory;
    /// <summary>
    /// Construct an XML parser that uses a single instance QueryParser for handling UserQuery tags -
    /// all parse operations are synchronised on this parser
    /// </summary>
    /// <param name = "parser">A QueryParser which will be synchronized on during parse calls.</param>
    public CoreParser(Analyzer analyzer, QueryParser parser) : this(null, analyzer, parser)
    {
    }

    /// <summary>
    /// Constructs an XML parser that creates a QueryParser for each UserQuery request.
    /// </summary>
    /// <param name = "defaultField">The default field name used by QueryParsers constructed for UserQuery tags</param>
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
    /// Parses the given stream as XML file and returns a {@link Query}. By default this disallows
    /// external entities for security reasons.
    /// </summary>
    public virtual Query Parse(System.IO.Stream xmlStream)
    {
        return GetQuery(ParseXML(xmlStream).GetDocumentElement());
    }

    // for test use
    internal virtual SpanQuery ParseAsSpanQuery(System.IO.Stream xmlStream)
    {
        return GetSpanQuery(ParseXML(xmlStream).GetDocumentElement());
    }

    public virtual void AddQueryBuilder(string nodeName, QueryBuilder builder)
    {
        queryFactory.AddBuilder(nodeName, builder);
    }

    public virtual void AddSpanBuilder(string nodeName, SpanQueryBuilder builder)
    {
        spanFactory.AddBuilder(nodeName, builder);
    }

    public virtual void AddSpanQueryBuilder(string nodeName, SpanQueryBuilder builder)
    {
        queryFactory.AddBuilder(nodeName, builder);
        spanFactory.AddBuilder(nodeName, builder);
    }

    /// <summary>
    /// Returns a SAX {@link EntityResolver} to be used by {@link DocumentBuilder}. By default this
    /// returns {@link #DISALLOW_EXTERNAL_ENTITY_RESOLVER}, which disallows the expansion of external
    /// entities (for security reasons). To restore legacy behavior, override this method to return
    /// {@code null}.
    /// </summary>
    protected virtual EntityResolver GetEntityResolver()
    {
        return DISALLOW_EXTERNAL_ENTITY_RESOLVER;
    }

    /// <summary>
    /// Subclass and override to return a SAX {@link ErrorHandler} to be used by {@link
    /// DocumentBuilder}. By default this returns {@code null} so no error handler is used. This method
    /// can be used to redirect XML parse errors/warnings to a custom logger.
    /// </summary>
    protected virtual ErrorHandler GetErrorHandler()
    {
        return null;
    }

    private Lucene.Document.Document ParseXML(System.IO.Stream pXmlFile)
    {
        DocumentBuilderFactory dbf = DocumentBuilderFactory.NewInstance();
        dbf.SetValidating(false);
        try
        {
            dbf.SetFeature(XMLConstants.FEATURE_SECURE_PROCESSING, true);
        }
        catch (ParserConfigurationException e)
        {
        }

        DocumentBuilder db;
        try
        {
            db = dbf.NewDocumentBuilder();
        }
        catch (Exception se)
        {
            throw new ParserException("XML Parser configuration error.", se);
        }

        try
        {
            db.SetEntityResolver(GetEntityResolver());
            db.SetErrorHandler(GetErrorHandler());
            return db.Parse(pXmlFile);
        }
        catch (Exception se)
        {
            throw new ParserException("Error parsing XML stream: " + se, se);
        }
    }

    public virtual Query GetQuery(Element e)
    {
        return queryFactory.GetQuery(e);
    }

    public virtual SpanQuery GetSpanQuery(Element e)
    {
        return spanFactory.GetSpanQuery(e);
    }

    public static readonly EntityResolver DISALLOW_EXTERNAL_ENTITY_RESOLVER = ((string publicId, string systemId) =>
    {
        throw new SAXException(String.Format(Locale.ENGLISH, "External Entity resolving unsupported:  publicId=\"{0}\" systemId=\"{1}\"", publicId, systemId));
    });
}
