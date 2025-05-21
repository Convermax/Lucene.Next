using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Util.Automaton;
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

namespace Org.Apache.Lucene.Search;
public class TestFieldCacheRewriteMethod : TestRegexpRandom2
{
    /// <summary>
    /// Test fieldcache rewrite against filter rewrite
    /// </summary>
    protected override void AssertSame(string regexp)
    {
        RegexpQuery fieldCache = new RegexpQuery(new Term(fieldName, regexp), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, new DocValuesRewriteMethod());
        RegexpQuery filter = new RegexpQuery(new Term(fieldName, regexp), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, MultiTermQuery.CONSTANT_SCORE_REWRITE);
        RegexpQuery filter2 = new RegexpQuery(new Term(fieldName, regexp), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, MultiTermQuery.CONSTANT_SCORE_BLENDED_REWRITE);
        TopDocs fieldCacheDocs = searcher1.Search(fieldCache, 25);
        TopDocs filterDocs = searcher2.Search(filter, 25);
        TopDocs filter2Docs = searcher2.Search(filter2, 25);
        CheckHits.CheckEqual(fieldCache, fieldCacheDocs.scoreDocs, filterDocs.scoreDocs);
        CheckHits.CheckEqual(fieldCache, fieldCacheDocs.scoreDocs, filter2Docs.scoreDocs);
    }

    public virtual void TestEquals()
    {
        {
            RegexpQuery a1 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.NONE);
            RegexpQuery a2 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.NONE);
            RegexpQuery b = new RegexpQuery(new Term(fieldName, "[bB]"), RegExp.NONE);
            AssertEquals(a1, a2);
            AssertFalse(a1.Equals(b));
            QueryUtils.Check(a1);
        }

        {
            RegexpQuery a1 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, new DocValuesRewriteMethod());
            RegexpQuery a2 = new RegexpQuery(new Term(fieldName, "[aA]"), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, new DocValuesRewriteMethod());
            RegexpQuery b = new RegexpQuery(new Term(fieldName, "[bB]"), RegExp.NONE, 0, ((name) => null), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT, new DocValuesRewriteMethod());
            AssertEquals(a1, a2);
            AssertFalse(a1.Equals(b));
            QueryUtils.Check(a1);
        }
    }
}