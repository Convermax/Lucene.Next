using Lucene.Document;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search;
using Lucene.Store;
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

namespace Lucene.Queries.Spans;
public class TestSpanExplanations : BaseSpanExplanationTestCase
{
    private static readonly string FIELD_CONTENT = "content";
    public virtual void TestST1()
    {
        SpanQuery q = St("w1");
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestST2()
    {
        SpanQuery q = St("w1");
        Qtest(new BoostQuery(q, 1000), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestST4()
    {
        SpanQuery q = St("xx");
        Qtest(q, new int[] { 2, 3 });
    }

    public virtual void TestST5()
    {
        SpanQuery q = St("xx");
        Qtest(new BoostQuery(q, 1000), new int[] { 2, 3 });
    }

    public virtual void TestSF1()
    {
        SpanQuery q = Sf(("w1"), 1);
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSF2()
    {
        SpanQuery q = Sf(("w1"), 1);
        Qtest(new BoostQuery(q, 1000), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSF4()
    {
        SpanQuery q = Sf(("xx"), 2);
        Qtest(q, new int[] { 2 });
    }

    public virtual void TestSF5()
    {
        SpanQuery q = Sf(("yy"), 2);
        Qtest(q, new int[] { });
    }

    public virtual void TestSF6()
    {
        SpanQuery q = Sf(("yy"), 4);
        Qtest(new BoostQuery(q, 1000), new int[] { 2 });
    }

    public virtual void TestSO1()
    {
        SpanQuery q = Sor("w1", "QQ");
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSO2()
    {
        SpanQuery q = Sor("w1", "w3", "zz");
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSO3()
    {
        SpanQuery q = Sor("w5", "QQ", "yy");
        Qtest(q, new int[] { 0, 2, 3 });
    }

    public virtual void TestSO4()
    {
        SpanQuery q = Sor("w5", "QQ", "yy");
        Qtest(q, new int[] { 0, 2, 3 });
    }

    public virtual void TestSNear1()
    {
        SpanQuery q = Snear("w1", "QQ", 100, true);
        Qtest(q, new int[] { });
    }

    public virtual void TestSNear2()
    {
        SpanQuery q = Snear("w1", "xx", 100, true);
        Qtest(q, new int[] { 2, 3 });
    }

    public virtual void TestSNear3()
    {
        SpanQuery q = Snear("w1", "xx", 0, true);
        Qtest(q, new int[] { 2 });
    }

    public virtual void TestSNear4()
    {
        SpanQuery q = Snear("w1", "xx", 1, true);
        Qtest(q, new int[] { 2, 3 });
    }

    public virtual void TestSNear5()
    {
        SpanQuery q = Snear("xx", "w1", 0, false);
        Qtest(q, new int[] { 2 });
    }

    public virtual void TestSNear6()
    {
        SpanQuery q = Snear("w1", "w2", "QQ", 100, true);
        Qtest(q, new int[] { });
    }

    public virtual void TestSNear7()
    {
        SpanQuery q = Snear("w1", "xx", "w2", 100, true);
        Qtest(q, new int[] { 2, 3 });
    }

    public virtual void TestSNear8()
    {
        SpanQuery q = Snear("w1", "xx", "w2", 0, true);
        Qtest(q, new int[] { 2 });
    }

    public virtual void TestSNear9()
    {
        SpanQuery q = Snear("w1", "xx", "w2", 1, true);
        Qtest(q, new int[] { 2, 3 });
    }

    public virtual void TestSNear10()
    {
        SpanQuery q = Snear("xx", "w1", "w2", 0, false);
        Qtest(q, new int[] { 2 });
    }

    public virtual void TestSNear11()
    {
        SpanQuery q = Snear("w1", "w2", "w3", 1, true);
        Qtest(q, new int[] { 0, 1 });
    }

    public virtual void TestSNot1()
    {
        SpanQuery q = Snot(Sf("w1", 10), St("QQ"));
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSNot2()
    {
        SpanQuery q = Snot(Sf("w1", 10), St("QQ"));
        Qtest(new BoostQuery(q, 1000), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSNot4()
    {
        SpanQuery q = Snot(Sf("w1", 10), St("xx"));
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSNot5()
    {
        SpanQuery q = Snot(Sf("w1", 10), St("xx"));
        Qtest(new BoostQuery(q, 1000), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSNot7()
    {
        SpanQuery f = Snear("w1", "w3", 10, true);
        SpanQuery q = Snot(f, St("xx"));
        Qtest(q, new int[] { 0, 1, 3 });
    }

    public virtual void TestSNot10()
    {
        SpanQuery t = St("xx");
        SpanQuery q = Snot(Snear("w1", "w3", 10, true), t);
        Qtest(q, new int[] { 0, 1, 3 });
    }

    public virtual void TestExplainWithoutScoring()
    {
        SpanNearQuery query = new SpanNearQuery(new SpanQuery[] { new SpanTermQuery(new Term(FIELD_CONTENT, "dolor")), new SpanTermQuery(new Term(FIELD_CONTENT, "lorem")) }, 0, true);
        using (Lucene.Store.Directory rd = NewDirectory())
        {
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(rd, NewIndexWriterConfig(analyzer)))
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewTextField(FIELD_CONTENT, "dolor lorem ipsum", Field.Store.YES));
                writer.AddDocument(doc);
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(rd))
            {
                IndexSearcher indexSearcher = NewSearcher(reader);
                SpanWeight spanWeight = query.CreateWeight(indexSearcher, ScoreMode.COMPLETE_NO_SCORES, 1F);
                LeafReaderContext ctx = indexSearcher.GetIndexReader().Leaves()[0];
                Explanation explanation = spanWeight.Explain(ctx, 0);
                AssertEquals(0F, explanation.GetValue());
                AssertEquals("match spanNear([content:dolor, content:lorem], 0, true) in 0 without score", explanation.GetDescription());
            }
        }
    }

    public virtual void Test1()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        PhraseQuery phraseQuery = new PhraseQuery(1, FIELD, "w1", "w2");
        q.Add(phraseQuery, Occur.MUST);
        q.Add(Snear(St("w2"), Sor("w5", "zz"), 4, true), Occur.SHOULD);
        q.Add(Snear(Sf("w3", 2), St("w2"), St("w3"), 5, true), Occur.SHOULD);
        Query t = new BooleanQuery.Builder().Add(new TermQuery(new Term(FIELD, "xx")), Occur.MUST).Add(MatchTheseItems(new int[] { 1, 3 }), Occur.FILTER).Build();
        q.Add(new BoostQuery(t, 1000), Occur.SHOULD);
        t = new ConstantScoreQuery(MatchTheseItems(new int[] { 0, 2 }));
        q.Add(new BoostQuery(t, 30), Occur.SHOULD);
        IList<Query> disjuncts = new List<Query>();
        disjuncts.Add(Snear(St("w2"), Sor("w5", "zz"), 4, true));
        disjuncts.Add(new TermQuery(new Term(FIELD, "QQ")));
        BooleanQuery.Builder xxYYZZ = new BooleanQuery.Builder();
        xxYYZZ.Add(new TermQuery(new Term(FIELD, "xx")), Occur.SHOULD);
        xxYYZZ.Add(new TermQuery(new Term(FIELD, "yy")), Occur.SHOULD);
        xxYYZZ.Add(new TermQuery(new Term(FIELD, "zz")), Occur.MUST_NOT);
        disjuncts.Add(xxYYZZ.Build());
        BooleanQuery.Builder xxW1 = new BooleanQuery.Builder();
        xxW1.Add(new TermQuery(new Term(FIELD, "xx")), Occur.MUST_NOT);
        xxW1.Add(new TermQuery(new Term(FIELD, "w1")), Occur.MUST_NOT);
        disjuncts.Add(xxW1.Build());
        IList<Query> disjuncts2 = new List<Query>();
        disjuncts2.Add(new TermQuery(new Term(FIELD, "w1")));
        disjuncts2.Add(new TermQuery(new Term(FIELD, "w2")));
        disjuncts2.Add(new TermQuery(new Term(FIELD, "w3")));
        disjuncts.Add(new DisjunctionMaxQuery(disjuncts2, 0.5F));
        q.Add(new DisjunctionMaxQuery(disjuncts, 0.2F), Occur.SHOULD);
        BooleanQuery.Builder b = new BooleanQuery.Builder();
        b.SetMinimumNumberShouldMatch(2);
        b.Add(Snear("w1", "w2", 1, true), Occur.SHOULD);
        b.Add(Snear("w2", "w3", 1, true), Occur.SHOULD);
        b.Add(Snear("w1", "w3", 3, true), Occur.SHOULD);
        q.Add(b.Build(), Occur.SHOULD);
        Qtest(q.Build(), new int[] { 0, 1, 2 });
    }

    public virtual void Test2()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        PhraseQuery phraseQuery = new PhraseQuery(1, FIELD, "w1", "w2");
        q.Add(phraseQuery, Occur.MUST);
        q.Add(Snear(St("w2"), Sor("w5", "zz"), 4, true), Occur.SHOULD);
        q.Add(Snear(Sf("w3", 2), St("w2"), St("w3"), 5, true), Occur.SHOULD);
        Query t = new BooleanQuery.Builder().Add(new TermQuery(new Term(FIELD, "xx")), Occur.MUST).Add(MatchTheseItems(new int[] { 1, 3 }), Occur.FILTER).Build();
        q.Add(new BoostQuery(t, 1000), Occur.SHOULD);
        t = new ConstantScoreQuery(MatchTheseItems(new int[] { 0, 2 }));
        q.Add(new BoostQuery(t, 20), Occur.SHOULD);
        IList<Query> disjuncts = new List<Query>();
        disjuncts.Add(Snear(St("w2"), Sor("w5", "zz"), 4, true));
        disjuncts.Add(new TermQuery(new Term(FIELD, "QQ")));
        BooleanQuery.Builder xxYYZZ = new BooleanQuery.Builder();
        xxYYZZ.Add(new TermQuery(new Term(FIELD, "xx")), Occur.SHOULD);
        xxYYZZ.Add(new TermQuery(new Term(FIELD, "yy")), Occur.SHOULD);
        xxYYZZ.Add(new TermQuery(new Term(FIELD, "zz")), Occur.MUST_NOT);
        disjuncts.Add(xxYYZZ.Build());
        BooleanQuery.Builder xxW1 = new BooleanQuery.Builder();
        xxW1.Add(new TermQuery(new Term(FIELD, "xx")), Occur.MUST_NOT);
        xxW1.Add(new TermQuery(new Term(FIELD, "w1")), Occur.MUST_NOT);
        disjuncts.Add(xxW1.Build());
        DisjunctionMaxQuery dm2 = new DisjunctionMaxQuery(DummyArrays.AsList(new TermQuery(new Term(FIELD, "w1")), new TermQuery(new Term(FIELD, "w2")), new TermQuery(new Term(FIELD, "w3"))), 0.5F);
        disjuncts.Add(dm2);
        q.Add(new DisjunctionMaxQuery(disjuncts, 0.2F), Occur.SHOULD);
        BooleanQuery.Builder builder = new BooleanQuery.Builder();
        builder.SetMinimumNumberShouldMatch(2);
        builder.Add(Snear("w1", "w2", 1, true), Occur.SHOULD);
        builder.Add(Snear("w2", "w3", 1, true), Occur.SHOULD);
        builder.Add(Snear("w1", "w3", 3, true), Occur.SHOULD);
        BooleanQuery b = builder.Build();
        q.Add(new BoostQuery(b, 0), Occur.SHOULD);
        Qtest(q.Build(), new int[] { 0, 1, 2 });
    }
}