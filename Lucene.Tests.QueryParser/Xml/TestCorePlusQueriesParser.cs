using Lucene.Analysis;
using Lucene.Search;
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

namespace Lucene.QueryParsers.Xml;

public class TestCorePlusQueriesParser : TestCoreParser
{
    protected override CoreParser NewCoreParser(string defaultField, Analyzer analyzer)
    {
        return new CorePlusQueriesParser(defaultField, analyzer);
    }

    public virtual void TestLikeThisQueryXML()
    {
        Query q = Parse("LikeThisQuery.xml");
        DumpResults("like this", q, 5);
    }
}
