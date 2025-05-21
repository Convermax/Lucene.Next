using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Search.BooleanClause;
using Org.Apache.Lucene.Tests.Util;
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
public class TestBoostQuery : LuceneTestCase
{
    public virtual void TestValidation()
    {
        ArgumentException e = ExpectThrows(typeof(ArgumentException), (() => new BoostQuery(new MatchAllDocsQuery(), -3)));
        AssertEquals("boost must be a positive float, got -3.0", e.GetMessage());
        e = ExpectThrows(typeof(ArgumentException), (() => new BoostQuery(new MatchAllDocsQuery(), -0F)));
        AssertEquals("boost must be a positive float, got -0.0", e.GetMessage());
        e = ExpectThrows(typeof(ArgumentException), (() => new BoostQuery(new MatchAllDocsQuery(), Float.NaN)));
        AssertEquals("boost must be a positive float, got NaN", e.GetMessage());
    }

    public virtual void TestEquals()
    {
        float boost = Random().NextFloat() * 3;
        BoostQuery q1 = new BoostQuery(new MatchAllDocsQuery(), boost);
        BoostQuery q2 = new BoostQuery(new MatchAllDocsQuery(), boost);
        AssertEquals(q1, q2);
        AssertEquals(q1.GetBoost(), q2.GetBoost(), 0F);
        float boost2 = boost;
        while (boost == boost2)
        {
            boost2 = Random().NextFloat() * 3;
        }

        BoostQuery q3 = new BoostQuery(new MatchAllDocsQuery(), boost2);
        AssertFalse(q1.Equals(q3));
        AssertFalse(q1.GetHashCode() == q3.GetHashCode());
    }

    public virtual void TestToString()
    {
        AssertEquals("(foo:bar)^2.0", new BoostQuery(new TermQuery(new Term("foo", "bar")), 2).ToString());
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "baz")), Occur.SHOULD).Build();
        AssertEquals("(foo:bar foo:baz)^2.0", new BoostQuery(bq, 2).ToString());
    }

    public virtual void TestRewrite()
    {
        IndexSearcher searcher = new IndexSearcher(new MultiReader());
        // inner queries are rewritten
        Query q = new BoostQuery(new PhraseQuery("foo", "bar"), 2);
        AssertEquals(new BoostQuery(new TermQuery(new Term("foo", "bar")), 2), searcher.Rewrite(q));
        // boosts are merged
        q = new BoostQuery(new BoostQuery(new MatchAllDocsQuery(), 3), 2);
        AssertEquals(new BoostQuery(new MatchAllDocsQuery(), 6), searcher.Rewrite(q));
        // scores are not computed when the boost is 0
        q = new BoostQuery(new MatchAllDocsQuery(), 0);
        AssertEquals(new BoostQuery(new ConstantScoreQuery(new MatchAllDocsQuery()), 0), searcher.Rewrite(q));
    }

    public virtual void TestRewriteBubblesUpMatchNoDocsQuery()
    {
        IndexSearcher searcher = NewSearcher(new MultiReader());
        Query query = new BoostQuery(new MatchNoDocsQuery(), 2F);
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
        query = new BoostQuery(new MatchNoDocsQuery(), 0F);
        AssertEquals(new MatchNoDocsQuery(), searcher.Rewrite(query));
    }
}