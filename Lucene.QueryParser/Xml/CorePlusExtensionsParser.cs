using Lucene.Analysis;
using Lucene.QueryParsers.Classic;
using Lucene.QueryParsers.Xml.Builders;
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

namespace Lucene.QueryParsers.Xml;

/// <summary>
/// Assembles a QueryBuilder which uses Query objects from Lucene's <c>sandbox</c> and <c>queries</c> modules in addition to core queries.
/// </summary>
public class CorePlusExtensionsParser : CorePlusQueriesParser
{
    /// <summary>
    /// Construct an XML parser that uses a single instance QueryParser for handling UserQuery tags -
    /// all parse operations are synchronized on this parser
    /// </summary>
    /// <param name = "parser">A QueryParser which will be synchronized on during parse calls.</param>
    public CorePlusExtensionsParser(Analyzer analyzer, QueryParser parser) : this(null, analyzer, parser)
    {
    }

    /// <summary>
    /// Constructs an XML parser that creates a QueryParser for each UserQuery request.
    /// </summary>
    /// <param name = "defaultField">The default field name used by QueryParsers constructed for UserQuery tags</param>
    public CorePlusExtensionsParser(string defaultField, Analyzer analyzer) : this(defaultField, analyzer, null)
    {
    }

    private CorePlusExtensionsParser(string defaultField, Analyzer analyzer, QueryParser parser) : base(defaultField, analyzer, parser)
    {
        queryFactory.AddBuilder("FuzzyLikeThisQuery", new FuzzyLikeThisQueryBuilder(analyzer));
    }
}
