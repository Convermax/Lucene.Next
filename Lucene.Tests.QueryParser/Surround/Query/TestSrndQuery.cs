using Lucene.Queryparser.Surround.Parser;
using Lucene.Search;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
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

namespace Lucene.Queryparser.Surround.Query;
public class TestSrndQuery : LuceneTestCase
{
    internal virtual void CheckEqualParsings(string s1, string s2)
    {
        string fieldName = "foo";
        BasicQueryFactory qf = new BasicQueryFactory(16);
        Query lq1, lq2;
        lq1 = QueryParser.Parse(s1).MakeLuceneQueryField(fieldName, qf);
        lq2 = QueryParser.Parse(s2).MakeLuceneQueryField(fieldName, qf);
        QueryUtils.CheckEqual(lq1, lq2);
    }

    [Test]
    public virtual void TestHashEquals()
    {
        // grab some sample queries from Test02Boolean and Test03Distance and
        // check there hashes and equals
        CheckEqualParsings("word1 w word2", " word1  w  word2 ");
        CheckEqualParsings("2N(w1,w2,w3)", " 2N(w1, w2 , w3)");
        CheckEqualParsings("abc?", " abc? ");
        CheckEqualParsings("w*rd?", " w*rd?");
    }
}