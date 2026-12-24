using Lucene.Analysis;
using Lucene.Queryparser.Classic;
using Lucene.Queryparser.Xml.Builders;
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

public class CorePlusQueriesParser : CoreParser
{
    /// <summary>
    /// Construct an XML parser that uses a single instance QueryParser for handling UserQuery tags -
    /// all parse operations are synchronized on this parser
    /// </summary>
    /// <param name = "parser">A QueryParser which will be synchronized on during parse calls.</param>
    public CorePlusQueriesParser(Analyzer analyzer, QueryParser parser) : this(null, analyzer, parser)
    {
    }

    /// <summary>
    /// Constructs an XML parser that creates a QueryParser for each UserQuery request.
    /// </summary>
    /// <param name = "defaultField">The default field name used by QueryParsers constructed for UserQuery tags</param>
    public CorePlusQueriesParser(string defaultField, Analyzer analyzer) : this(defaultField, analyzer, null)
    {
    }

    protected CorePlusQueriesParser(string defaultField, Analyzer analyzer, QueryParser parser) : base(defaultField, analyzer, parser)
    {
        string[] fields = new[]
        {
            "contents"
        };
        queryFactory.AddBuilder("LikeThisQuery", new LikeThisQueryBuilder(analyzer, fields));
    }
}
