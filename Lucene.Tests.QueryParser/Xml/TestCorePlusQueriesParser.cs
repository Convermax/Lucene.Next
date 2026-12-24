using Lucene.Analysis;
using Lucene.Search;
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
