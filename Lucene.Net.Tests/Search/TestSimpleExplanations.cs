using Lucene.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Search;
public class TestSimpleExplanations : BaseExplanationTestCase
{
    public virtual void TestT1()
    {
        Qtest(new TermQuery(new Term(FIELD, "w1")), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestT2()
    {
        TermQuery termQuery = new TermQuery(new Term(FIELD, "w1"));
        Qtest(new BoostQuery(termQuery, 100), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMA1()
    {
        Qtest(MatchAllDocsQuery.INSTANCE, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMA2()
    {
        Query q = MatchAllDocsQuery.INSTANCE;
        Qtest(new BoostQuery(q, 1000), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestP1()
    {
        PhraseQuery phraseQuery = new PhraseQuery(FIELD, "w1", "w2");
        Qtest(phraseQuery, new int[] { 0 });
    }

    public virtual void TestP2()
    {
        PhraseQuery phraseQuery = new PhraseQuery(FIELD, "w1", "w3");
        Qtest(phraseQuery, new int[] { 1, 3 });
    }

    public virtual void TestP3()
    {
        PhraseQuery phraseQuery = new PhraseQuery(1, FIELD, "w1", "w2");
        Qtest(phraseQuery, new int[] { 0, 1, 2 });
    }

    public virtual void TestP4()
    {
        PhraseQuery phraseQuery = new PhraseQuery(1, FIELD, "w2", "w3");
        Qtest(phraseQuery, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestP5()
    {
        PhraseQuery phraseQuery = new PhraseQuery(1, FIELD, "w3", "w2");
        Qtest(phraseQuery, new int[] { 1, 3 });
    }

    public virtual void TestP6()
    {
        PhraseQuery phraseQuery = new PhraseQuery(2, FIELD, "w3", "w2");
        Qtest(phraseQuery, new int[] { 0, 1, 3 });
    }

    public virtual void TestP7()
    {
        PhraseQuery phraseQuery = new PhraseQuery(3, FIELD, "w3", "w2");
        Qtest(phraseQuery, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestCSQ1()
    {
        Query q = new ConstantScoreQuery(MatchTheseItems(new int[] { 0, 1, 2, 3 }));
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestCSQ2()
    {
        Query q = new ConstantScoreQuery(MatchTheseItems(new int[] { 1, 3 }));
        Qtest(q, new int[] { 1, 3 });
    }

    public virtual void TestCSQ3()
    {
        Query q = new ConstantScoreQuery(MatchTheseItems(new int[] { 0, 2 }));
        Qtest(new BoostQuery(q, 1000), new int[] { 0, 2 });
    }

    public virtual void TestDMQ1()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(new TermQuery(new Term(FIELD, "w1")), new TermQuery(new Term(FIELD, "w5"))), 0.0F);
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestDMQ2()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(new TermQuery(new Term(FIELD, "w1")), new TermQuery(new Term(FIELD, "w5"))), 0.5F);
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestDMQ3()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(new TermQuery(new Term(FIELD, "QQ")), new TermQuery(new Term(FIELD, "w5"))), 0.5F);
        Qtest(q, new int[] { 0 });
    }

    public virtual void TestDMQ4()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList(new TermQuery(new Term(FIELD, "QQ")), new TermQuery(new Term(FIELD, "xx"))), 0.5F);
        Qtest(q, new int[] { 2, 3 });
    }

    public virtual void TestDMQ5()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.SHOULD);
        booleanQuery.Add(new TermQuery(new Term(FIELD, "QQ")), BooleanClause.Occur.MUST_NOT);
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList<Query>(booleanQuery.Build(), new TermQuery(new Term(FIELD, "xx"))), 0.5F);
        Qtest(q, new int[] { 2, 3 });
    }

    public virtual void TestDMQ6()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.MUST_NOT);
        booleanQuery.Add(new TermQuery(new Term(FIELD, "w3")), BooleanClause.Occur.SHOULD);
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList<Query>(booleanQuery.Build(), new TermQuery(new Term(FIELD, "xx"))), 0.5F);
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestDMQ7()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.MUST_NOT);
        booleanQuery.Add(new TermQuery(new Term(FIELD, "w3")), BooleanClause.Occur.SHOULD);
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList<Query>(booleanQuery.Build(), new TermQuery(new Term(FIELD, "w2"))), 0.5F);
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestDMQ8()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.SHOULD);
        TermQuery boostedQuery = new TermQuery(new Term(FIELD, "w5"));
        booleanQuery.Add(new BoostQuery(boostedQuery, 100), BooleanClause.Occur.SHOULD);
        TermQuery xxBoostedQuery = new TermQuery(new Term(FIELD, "xx"));
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList<Query>(booleanQuery.Build(), new BoostQuery(xxBoostedQuery, 100000)), 0.5F);
        Qtest(q, new int[] { 0, 2, 3 });
    }

    public virtual void TestDMQ9()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.SHOULD);
        TermQuery boostedQuery = new TermQuery(new Term(FIELD, "w5"));
        booleanQuery.Add(new BoostQuery(boostedQuery, 100), BooleanClause.Occur.SHOULD);
        TermQuery xxBoostedQuery = new TermQuery(new Term(FIELD, "xx"));
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(DummyArrays.AsList<Query>(booleanQuery.Build(), new BoostQuery(xxBoostedQuery, 0)), 0.5F);
        Qtest(q, new int[] { 0, 2, 3 });
    }

    public virtual void TestMPQ1()
    {
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(Ta(new string[] { "w1" }));
        qb.Add(Ta(new string[] { "w2", "w3", "xx" }));
        Qtest(qb.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMPQ2()
    {
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(Ta(new string[] { "w1" }));
        qb.Add(Ta(new string[] { "w2", "w3" }));
        Qtest(qb.Build(), new int[] { 0, 1, 3 });
    }

    public virtual void TestMPQ3()
    {
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(Ta(new string[] { "w1", "xx" }));
        qb.Add(Ta(new string[] { "w2", "w3" }));
        Qtest(qb.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMPQ4()
    {
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(Ta(new string[] { "w1" }));
        qb.Add(Ta(new string[] { "w2" }));
        Qtest(qb.Build(), new int[] { 0 });
    }

    public virtual void TestMPQ5()
    {
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(Ta(new string[] { "w1" }));
        qb.Add(Ta(new string[] { "w2" }));
        qb.SetSlop(1);
        Qtest(qb.Build(), new int[] { 0, 1, 2 });
    }

    public virtual void TestMPQ6()
    {
        MultiPhraseQuery.Builder qb = new MultiPhraseQuery.Builder();
        qb.Add(Ta(new string[] { "w1", "w3" }));
        qb.Add(Ta(new string[] { "w2" }));
        qb.SetSlop(1);
        Qtest(qb.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ1()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.MUST);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ2()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(FIELD, "w3")), BooleanClause.Occur.MUST);
        Qtest(query.Build(), new int[] { 2, 3 });
    }

    public virtual void TestBQ3()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term(FIELD, "w3")), BooleanClause.Occur.MUST);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ4()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.MUST_NOT);
        innerQuery.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.SHOULD);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.SHOULD);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ5()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FIELD, "qq")), BooleanClause.Occur.MUST);
        innerQuery.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.SHOULD);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.SHOULD);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ6()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FIELD, "qq")), BooleanClause.Occur.MUST_NOT);
        innerQuery.Add(new TermQuery(new Term(FIELD, "w5")), BooleanClause.Occur.SHOULD);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.MUST_NOT);
        Qtest(outerQuery.Build(), new int[] { 1, 2, 3 });
    }

    public virtual void TestBQ7()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.MUST);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FIELD, "qq")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.SHOULD);
        childLeft.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.MUST_NOT);
        innerQuery.Add(childLeft.Build(), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(FIELD, "w3")), BooleanClause.Occur.MUST);
        childRight.Add(new TermQuery(new Term(FIELD, "w4")), BooleanClause.Occur.MUST);
        innerQuery.Add(childRight.Build(), BooleanClause.Occur.SHOULD);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.MUST);
        Qtest(outerQuery.Build(), new int[] { 0 });
    }

    public virtual void TestBQ8()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.MUST);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FIELD, "qq")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.SHOULD);
        childLeft.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.MUST_NOT);
        innerQuery.Add(childLeft.Build(), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(FIELD, "w3")), BooleanClause.Occur.MUST);
        childRight.Add(new TermQuery(new Term(FIELD, "w4")), BooleanClause.Occur.MUST);
        innerQuery.Add(childRight.Build(), BooleanClause.Occur.SHOULD);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.SHOULD);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ9()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.MUST);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FIELD, "qq")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.MUST_NOT);
        childLeft.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.SHOULD);
        innerQuery.Add(childLeft.Build(), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(FIELD, "w3")), BooleanClause.Occur.MUST);
        childRight.Add(new TermQuery(new Term(FIELD, "w4")), BooleanClause.Occur.MUST);
        innerQuery.Add(childRight.Build(), BooleanClause.Occur.MUST_NOT);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.SHOULD);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ10()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.MUST);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FIELD, "qq")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.MUST_NOT);
        childLeft.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.SHOULD);
        innerQuery.Add(childLeft.Build(), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(FIELD, "w3")), BooleanClause.Occur.MUST);
        childRight.Add(new TermQuery(new Term(FIELD, "w4")), BooleanClause.Occur.MUST);
        innerQuery.Add(childRight.Build(), BooleanClause.Occur.MUST_NOT);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.MUST);
        Qtest(outerQuery.Build(), new int[] { 1 });
    }

    public virtual void TestBQ11()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        TermQuery boostedQuery = new TermQuery(new Term(FIELD, "w1"));
        query.Add(new BoostQuery(boostedQuery, 1000), BooleanClause.Occur.SHOULD);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ14()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term(FIELD, "QQQQQ")), BooleanClause.Occur.SHOULD);
        q.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        Qtest(q.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ15()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term(FIELD, "QQQQQ")), BooleanClause.Occur.MUST_NOT);
        q.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        Qtest(q.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ16()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term(FIELD, "QQQQQ")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        booleanQuery.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.MUST_NOT);
        q.Add(booleanQuery.Build(), BooleanClause.Occur.SHOULD);
        Qtest(q.Build(), new int[] { 0, 1 });
    }

    public virtual void TestBQ17()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        booleanQuery.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.MUST_NOT);
        q.Add(booleanQuery.Build(), BooleanClause.Occur.SHOULD);
        Qtest(q.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ19()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.MUST_NOT);
        query.Add(new TermQuery(new Term(FIELD, "w3")), BooleanClause.Occur.SHOULD);
        Qtest(query.Build(), new int[] { 0, 1 });
    }

    public virtual void TestBQ20()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.SetMinimumNumberShouldMatch(2);
        q.Add(new TermQuery(new Term(FIELD, "QQQQQ")), BooleanClause.Occur.SHOULD);
        q.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.SHOULD);
        q.Add(new TermQuery(new Term(FIELD, "zz")), BooleanClause.Occur.SHOULD);
        q.Add(new TermQuery(new Term(FIELD, "w5")), BooleanClause.Occur.SHOULD);
        q.Add(new TermQuery(new Term(FIELD, "w4")), BooleanClause.Occur.SHOULD);
        Qtest(q.Build(), new int[] { 0, 3 });
    }

    public virtual void TestBQ21()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.SHOULD);
        q.Add(new TermQuery(new Term(FIELD, "zz")), BooleanClause.Occur.SHOULD);
        Qtest(q.Build(), new int[] { 1, 2, 3 });
    }

    public virtual void TestBQ23()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.FILTER);
        query.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.FILTER);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ24()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.FILTER);
        query.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.SHOULD);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ25()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.FILTER);
        query.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.MUST);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ26()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.FILTER);
        query.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.MUST_NOT);
        Qtest(query.Build(), new int[] { 0, 1 });
    }

    public virtual void TestMultiFieldBQ1()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(ALTFIELD, "w2")), BooleanClause.Occur.MUST);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ2()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.MUST);
        query.Add(new TermQuery(new Term(ALTFIELD, "w3")), BooleanClause.Occur.MUST);
        Qtest(query.Build(), new int[] { 2, 3 });
    }

    public virtual void TestMultiFieldBQ3()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FIELD, "yy")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term(ALTFIELD, "w3")), BooleanClause.Occur.MUST);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ4()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.MUST_NOT);
        innerQuery.Add(new TermQuery(new Term(ALTFIELD, "w2")), BooleanClause.Occur.SHOULD);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.SHOULD);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ5()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(ALTFIELD, "qq")), BooleanClause.Occur.MUST);
        innerQuery.Add(new TermQuery(new Term(ALTFIELD, "w2")), BooleanClause.Occur.SHOULD);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.SHOULD);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ6()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(ALTFIELD, "qq")), BooleanClause.Occur.MUST_NOT);
        innerQuery.Add(new TermQuery(new Term(ALTFIELD, "w5")), BooleanClause.Occur.SHOULD);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.MUST_NOT);
        Qtest(outerQuery.Build(), new int[] { 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ7()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.MUST);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(ALTFIELD, "qq")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(ALTFIELD, "xx")), BooleanClause.Occur.SHOULD);
        childLeft.Add(new TermQuery(new Term(ALTFIELD, "w2")), BooleanClause.Occur.MUST_NOT);
        innerQuery.Add(childLeft.Build(), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(ALTFIELD, "w3")), BooleanClause.Occur.MUST);
        childRight.Add(new TermQuery(new Term(ALTFIELD, "w4")), BooleanClause.Occur.MUST);
        innerQuery.Add(childRight.Build(), BooleanClause.Occur.SHOULD);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.MUST);
        Qtest(outerQuery.Build(), new int[] { 0 });
    }

    public virtual void TestMultiFieldBQ8()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(ALTFIELD, "w1")), BooleanClause.Occur.MUST);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FIELD, "qq")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(ALTFIELD, "xx")), BooleanClause.Occur.SHOULD);
        childLeft.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.MUST_NOT);
        innerQuery.Add(childLeft.Build(), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(ALTFIELD, "w3")), BooleanClause.Occur.MUST);
        childRight.Add(new TermQuery(new Term(FIELD, "w4")), BooleanClause.Occur.MUST);
        innerQuery.Add(childRight.Build(), BooleanClause.Occur.SHOULD);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.SHOULD);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ9()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.MUST);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(ALTFIELD, "qq")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.MUST_NOT);
        childLeft.Add(new TermQuery(new Term(FIELD, "w2")), BooleanClause.Occur.SHOULD);
        innerQuery.Add(childLeft.Build(), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(ALTFIELD, "w3")), BooleanClause.Occur.MUST);
        childRight.Add(new TermQuery(new Term(FIELD, "w4")), BooleanClause.Occur.MUST);
        innerQuery.Add(childRight.Build(), BooleanClause.Occur.MUST_NOT);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.SHOULD);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ10()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FIELD, "w1")), BooleanClause.Occur.MUST);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(ALTFIELD, "qq")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FIELD, "xx")), BooleanClause.Occur.MUST_NOT);
        childLeft.Add(new TermQuery(new Term(ALTFIELD, "w2")), BooleanClause.Occur.SHOULD);
        innerQuery.Add(childLeft.Build(), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(ALTFIELD, "w3")), BooleanClause.Occur.MUST);
        childRight.Add(new TermQuery(new Term(FIELD, "w4")), BooleanClause.Occur.MUST);
        innerQuery.Add(childRight.Build(), BooleanClause.Occur.MUST_NOT);
        outerQuery.Add(innerQuery.Build(), BooleanClause.Occur.MUST);
        Qtest(outerQuery.Build(), new int[] { 1 });
    }

    public virtual void TestMultiFieldBQofPQ1()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(FIELD, "w1", "w2");
        query.Add(leftChild, BooleanClause.Occur.SHOULD);
        PhraseQuery rightChild = new PhraseQuery(ALTFIELD, "w1", "w2");
        query.Add(rightChild, BooleanClause.Occur.SHOULD);
        Qtest(query.Build(), new int[] { 0 });
    }

    public virtual void TestMultiFieldBQofPQ2()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(FIELD, "w1", "w3");
        query.Add(leftChild, BooleanClause.Occur.SHOULD);
        PhraseQuery rightChild = new PhraseQuery(ALTFIELD, "w1", "w3");
        query.Add(rightChild, BooleanClause.Occur.SHOULD);
        Qtest(query.Build(), new int[] { 1, 3 });
    }

    public virtual void TestMultiFieldBQofPQ3()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(1, FIELD, "w1", "w2");
        query.Add(leftChild, BooleanClause.Occur.SHOULD);
        PhraseQuery rightChild = new PhraseQuery(1, ALTFIELD, "w1", "w2");
        query.Add(rightChild, BooleanClause.Occur.SHOULD);
        Qtest(query.Build(), new int[] { 0, 1, 2 });
    }

    public virtual void TestMultiFieldBQofPQ4()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(1, FIELD, "w2", "w3");
        query.Add(leftChild, BooleanClause.Occur.SHOULD);
        PhraseQuery rightChild = new PhraseQuery(1, ALTFIELD, "w2", "w3");
        query.Add(rightChild, BooleanClause.Occur.SHOULD);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQofPQ5()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(1, FIELD, "w3", "w2");
        query.Add(leftChild, BooleanClause.Occur.SHOULD);
        PhraseQuery rightChild = new PhraseQuery(1, ALTFIELD, "w3", "w2");
        query.Add(rightChild, BooleanClause.Occur.SHOULD);
        Qtest(query.Build(), new int[] { 1, 3 });
    }

    public virtual void TestMultiFieldBQofPQ6()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(2, FIELD, "w3", "w2");
        query.Add(leftChild, BooleanClause.Occur.SHOULD);
        PhraseQuery rightChild = new PhraseQuery(2, ALTFIELD, "w3", "w2");
        query.Add(rightChild, BooleanClause.Occur.SHOULD);
        Qtest(query.Build(), new int[] { 0, 1, 3 });
    }

    public virtual void TestMultiFieldBQofPQ7()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(3, FIELD, "w3", "w2");
        query.Add(leftChild, BooleanClause.Occur.SHOULD);
        PhraseQuery rightChild = new PhraseQuery(1, ALTFIELD, "w3", "w2");
        query.Add(rightChild, BooleanClause.Occur.SHOULD);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSynonymQuery()
    {
        SynonymQuery query = new SynonymQuery.Builder(FIELD).AddTerm(new Term(FIELD, "w1")).AddTerm(new Term(FIELD, "w2")).Build();
        Qtest(query, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestEquality()
    {
        Explanation e1 = Explanation.Match(1F, "an explanation");
        Explanation e2 = Explanation.Match(1F, "an explanation", Explanation.Match(1F, "a subexplanation"));
        Explanation e25 = Explanation.Match(1F, "an explanation", Explanation.Match(1F, "a subexplanation", Explanation.Match(1F, "a subsubexplanation")));
        Explanation e3 = Explanation.Match(1F, "an explanation");
        Explanation e4 = Explanation.Match(2F, "an explanation");
        Explanation e5 = Explanation.NoMatch("an explanation");
        Explanation e6 = Explanation.NoMatch("an explanation", Explanation.Match(1F, "a subexplanation"));
        Explanation e7 = Explanation.NoMatch("an explanation");
        Explanation e8 = Explanation.Match(1F, "another explanation");
        AssertEquals(e1, e3);
        AssertFalse(e1.Equals(e2));
        AssertFalse(e2.Equals(e25));
        AssertFalse(e1.Equals(e4));
        AssertFalse(e1.Equals(e5));
        AssertEquals(e5, e7);
        AssertFalse(e5.Equals(e6));
        AssertFalse(e1.Equals(e8));
        AssertEquals(e1.GetHashCode(), e3.GetHashCode());
        AssertEquals(e5.GetHashCode(), e7.GetHashCode());
    }
}