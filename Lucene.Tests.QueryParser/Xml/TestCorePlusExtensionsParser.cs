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

public class TestCorePlusExtensionsParser : TestCorePlusQueriesParser
{
    protected override CoreParser NewCoreParser(string defaultField, Analyzer analyzer)
    {
        return new CorePlusExtensionsParser(defaultField, analyzer);
    }

    public virtual void TestFuzzyLikeThisQueryXML()
    {
        Query q = Parse("FuzzyLikeThisQuery.xml");
        // show rewritten fuzzyLikeThisQuery - see what is being matched on
        if (Verbose)
        {
            System.@out.Println(Rewrite(q));
        }

        DumpResults("FuzzyLikeThis", q, 5);
    }
}
