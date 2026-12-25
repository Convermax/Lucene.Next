using Lucene.Index;
using Lucene.Tests.Search;

namespace Lucene.Search;

public class TestSimpleExplanations : BaseExplanationTestCase
{
    public virtual void TestT1()
    {
        Qtest(new TermQuery(new Term(FieldName, "w1")), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestT2()
    {
        TermQuery termQuery = new TermQuery(new Term(FieldName, "w1"));
        Qtest(new BoostQuery(termQuery, 100), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMA1()
    {
        Qtest(MatchAllDocsQuery.Instance, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMA2()
    {
        Query q = MatchAllDocsQuery.Instance;
        Qtest(new BoostQuery(q, 1000), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestP1()
    {
        PhraseQuery phraseQuery = new PhraseQuery(FieldName, "w1", "w2");
        Qtest(phraseQuery, new int[] { 0 });
    }

    public virtual void TestP2()
    {
        PhraseQuery phraseQuery = new PhraseQuery(FieldName, "w1", "w3");
        Qtest(phraseQuery, new int[] { 1, 3 });
    }

    public virtual void TestP3()
    {
        PhraseQuery phraseQuery = new PhraseQuery(1, FieldName, "w1", "w2");
        Qtest(phraseQuery, new int[] { 0, 1, 2 });
    }

    public virtual void TestP4()
    {
        PhraseQuery phraseQuery = new PhraseQuery(1, FieldName, "w2", "w3");
        Qtest(phraseQuery, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestP5()
    {
        PhraseQuery phraseQuery = new PhraseQuery(1, FieldName, "w3", "w2");
        Qtest(phraseQuery, new int[] { 1, 3 });
    }

    public virtual void TestP6()
    {
        PhraseQuery phraseQuery = new PhraseQuery(2, FieldName, "w3", "w2");
        Qtest(phraseQuery, new int[] { 0, 1, 3 });
    }

    public virtual void TestP7()
    {
        PhraseQuery phraseQuery = new PhraseQuery(3, FieldName, "w3", "w2");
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
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(new TermQuery(new Term(FieldName, "w1")), new TermQuery(new Term(FieldName, "w5"))), 0.0F);
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestDMQ2()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(new TermQuery(new Term(FieldName, "w1")), new TermQuery(new Term(FieldName, "w5"))), 0.5F);
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestDMQ3()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(new TermQuery(new Term(FieldName, "QQ")), new TermQuery(new Term(FieldName, "w5"))), 0.5F);
        Qtest(q, new int[] { 0 });
    }

    public virtual void TestDMQ4()
    {
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList(new TermQuery(new Term(FieldName, "QQ")), new TermQuery(new Term(FieldName, "xx"))), 0.5F);
        Qtest(q, new int[] { 2, 3 });
    }

    public virtual void TestDMQ5()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FieldName, "yy")), Occur.Should);
        booleanQuery.Add(new TermQuery(new Term(FieldName, "QQ")), Occur.MustNot);
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList<Query>(booleanQuery.Build(), new TermQuery(new Term(FieldName, "xx"))), 0.5F);
        Qtest(q, new int[] { 2, 3 });
    }

    public virtual void TestDMQ6()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FieldName, "yy")), Occur.MustNot);
        booleanQuery.Add(new TermQuery(new Term(FieldName, "w3")), Occur.Should);
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList<Query>(booleanQuery.Build(), new TermQuery(new Term(FieldName, "xx"))), 0.5F);
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestDMQ7()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FieldName, "yy")), Occur.MustNot);
        booleanQuery.Add(new TermQuery(new Term(FieldName, "w3")), Occur.Should);
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList<Query>(booleanQuery.Build(), new TermQuery(new Term(FieldName, "w2"))), 0.5F);
        Qtest(q, new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestDMQ8()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FieldName, "yy")), Occur.Should);
        TermQuery boostedQuery = new TermQuery(new Term(FieldName, "w5"));
        booleanQuery.Add(new BoostQuery(boostedQuery, 100), Occur.Should);
        TermQuery xxBoostedQuery = new TermQuery(new Term(FieldName, "xx"));
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList<Query>(booleanQuery.Build(), new BoostQuery(xxBoostedQuery, 100000)), 0.5F);
        Qtest(q, new int[] { 0, 2, 3 });
    }

    public virtual void TestDMQ9()
    {
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FieldName, "yy")), Occur.Should);
        TermQuery boostedQuery = new TermQuery(new Term(FieldName, "w5"));
        booleanQuery.Add(new BoostQuery(boostedQuery, 100), Occur.Should);
        TermQuery xxBoostedQuery = new TermQuery(new Term(FieldName, "xx"));
        DisjunctionMaxQuery q = new DisjunctionMaxQuery(Arrays.AsList<Query>(booleanQuery.Build(), new BoostQuery(xxBoostedQuery, 0)), 0.5F);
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
        query.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Must);
        query.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Must);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ2()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "yy")), Occur.Must);
        query.Add(new TermQuery(new Term(FieldName, "w3")), Occur.Must);
        Qtest(query.Build(), new int[] { 2, 3 });
    }

    public virtual void TestBQ3()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "yy")), Occur.Should);
        query.Add(new TermQuery(new Term(FieldName, "w3")), Occur.Must);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ4()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FieldName, "xx")), Occur.MustNot);
        innerQuery.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Should);
        outerQuery.Add(innerQuery.Build(), Occur.Should);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ5()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FieldName, "qq")), Occur.Must);
        innerQuery.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Should);
        outerQuery.Add(innerQuery.Build(), Occur.Should);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ6()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FieldName, "qq")), Occur.MustNot);
        innerQuery.Add(new TermQuery(new Term(FieldName, "w5")), Occur.Should);
        outerQuery.Add(innerQuery.Build(), Occur.MustNot);
        Qtest(outerQuery.Build(), new int[] { 1, 2, 3 });
    }

    public virtual void TestBQ7()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Must);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FieldName, "qq")), Occur.Should);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FieldName, "xx")), Occur.Should);
        childLeft.Add(new TermQuery(new Term(FieldName, "w2")), Occur.MustNot);
        innerQuery.Add(childLeft.Build(), Occur.Should);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(FieldName, "w3")), Occur.Must);
        childRight.Add(new TermQuery(new Term(FieldName, "w4")), Occur.Must);
        innerQuery.Add(childRight.Build(), Occur.Should);
        outerQuery.Add(innerQuery.Build(), Occur.Must);
        Qtest(outerQuery.Build(), new int[] { 0 });
    }

    public virtual void TestBQ8()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Must);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FieldName, "qq")), Occur.Should);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FieldName, "xx")), Occur.Should);
        childLeft.Add(new TermQuery(new Term(FieldName, "w2")), Occur.MustNot);
        innerQuery.Add(childLeft.Build(), Occur.Should);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(FieldName, "w3")), Occur.Must);
        childRight.Add(new TermQuery(new Term(FieldName, "w4")), Occur.Must);
        innerQuery.Add(childRight.Build(), Occur.Should);
        outerQuery.Add(innerQuery.Build(), Occur.Should);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ9()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Must);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FieldName, "qq")), Occur.Should);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FieldName, "xx")), Occur.MustNot);
        childLeft.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Should);
        innerQuery.Add(childLeft.Build(), Occur.Should);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(FieldName, "w3")), Occur.Must);
        childRight.Add(new TermQuery(new Term(FieldName, "w4")), Occur.Must);
        innerQuery.Add(childRight.Build(), Occur.MustNot);
        outerQuery.Add(innerQuery.Build(), Occur.Should);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ10()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Must);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FieldName, "qq")), Occur.Should);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FieldName, "xx")), Occur.MustNot);
        childLeft.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Should);
        innerQuery.Add(childLeft.Build(), Occur.Should);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(FieldName, "w3")), Occur.Must);
        childRight.Add(new TermQuery(new Term(FieldName, "w4")), Occur.Must);
        innerQuery.Add(childRight.Build(), Occur.MustNot);
        outerQuery.Add(innerQuery.Build(), Occur.Must);
        Qtest(outerQuery.Build(), new int[] { 1 });
    }

    public virtual void TestBQ11()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        TermQuery boostedQuery = new TermQuery(new Term(FieldName, "w1"));
        query.Add(new BoostQuery(boostedQuery, 1000), Occur.Should);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ14()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term(FieldName, "QQQQQ")), Occur.Should);
        q.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        Qtest(q.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ15()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term(FieldName, "QQQQQ")), Occur.MustNot);
        q.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        Qtest(q.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ16()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term(FieldName, "QQQQQ")), Occur.Should);
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        booleanQuery.Add(new TermQuery(new Term(FieldName, "xx")), Occur.MustNot);
        q.Add(booleanQuery.Build(), Occur.Should);
        Qtest(q.Build(), new int[] { 0, 1 });
    }

    public virtual void TestBQ17()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Should);
        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        booleanQuery.Add(new TermQuery(new Term(FieldName, "xx")), Occur.MustNot);
        q.Add(booleanQuery.Build(), Occur.Should);
        Qtest(q.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ19()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "yy")), Occur.MustNot);
        query.Add(new TermQuery(new Term(FieldName, "w3")), Occur.Should);
        Qtest(query.Build(), new int[] { 0, 1 });
    }

    public virtual void TestBQ20()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.SetMinimumNumberShouldMatch(2);
        q.Add(new TermQuery(new Term(FieldName, "QQQQQ")), Occur.Should);
        q.Add(new TermQuery(new Term(FieldName, "yy")), Occur.Should);
        q.Add(new TermQuery(new Term(FieldName, "zz")), Occur.Should);
        q.Add(new TermQuery(new Term(FieldName, "w5")), Occur.Should);
        q.Add(new TermQuery(new Term(FieldName, "w4")), Occur.Should);
        Qtest(q.Build(), new int[] { 0, 3 });
    }

    public virtual void TestBQ21()
    {
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term(FieldName, "yy")), Occur.Should);
        q.Add(new TermQuery(new Term(FieldName, "zz")), Occur.Should);
        Qtest(q.Build(), new int[] { 1, 2, 3 });
    }

    public virtual void TestBQ23()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Filter);
        query.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Filter);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ24()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Filter);
        query.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Should);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ25()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Filter);
        query.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Must);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestBQ26()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Filter);
        query.Add(new TermQuery(new Term(FieldName, "xx")), Occur.MustNot);
        Qtest(query.Build(), new int[] { 0, 1 });
    }

    public virtual void TestMultiFieldBQ1()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Must);
        query.Add(new TermQuery(new Term(Altfield, "w2")), Occur.Must);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ2()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "yy")), Occur.Must);
        query.Add(new TermQuery(new Term(Altfield, "w3")), Occur.Must);
        Qtest(query.Build(), new int[] { 2, 3 });
    }

    public virtual void TestMultiFieldBQ3()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(FieldName, "yy")), Occur.Should);
        query.Add(new TermQuery(new Term(Altfield, "w3")), Occur.Must);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ4()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FieldName, "xx")), Occur.MustNot);
        innerQuery.Add(new TermQuery(new Term(Altfield, "w2")), Occur.Should);
        outerQuery.Add(innerQuery.Build(), Occur.Should);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ5()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(Altfield, "qq")), Occur.Must);
        innerQuery.Add(new TermQuery(new Term(Altfield, "w2")), Occur.Should);
        outerQuery.Add(innerQuery.Build(), Occur.Should);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ6()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Should);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(Altfield, "qq")), Occur.MustNot);
        innerQuery.Add(new TermQuery(new Term(Altfield, "w5")), Occur.Should);
        outerQuery.Add(innerQuery.Build(), Occur.MustNot);
        Qtest(outerQuery.Build(), new int[] { 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ7()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Must);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(Altfield, "qq")), Occur.Should);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(Altfield, "xx")), Occur.Should);
        childLeft.Add(new TermQuery(new Term(Altfield, "w2")), Occur.MustNot);
        innerQuery.Add(childLeft.Build(), Occur.Should);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(Altfield, "w3")), Occur.Must);
        childRight.Add(new TermQuery(new Term(Altfield, "w4")), Occur.Must);
        innerQuery.Add(childRight.Build(), Occur.Should);
        outerQuery.Add(innerQuery.Build(), Occur.Must);
        Qtest(outerQuery.Build(), new int[] { 0 });
    }

    public virtual void TestMultiFieldBQ8()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(Altfield, "w1")), Occur.Must);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(FieldName, "qq")), Occur.Should);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(Altfield, "xx")), Occur.Should);
        childLeft.Add(new TermQuery(new Term(FieldName, "w2")), Occur.MustNot);
        innerQuery.Add(childLeft.Build(), Occur.Should);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(Altfield, "w3")), Occur.Must);
        childRight.Add(new TermQuery(new Term(FieldName, "w4")), Occur.Must);
        innerQuery.Add(childRight.Build(), Occur.Should);
        outerQuery.Add(innerQuery.Build(), Occur.Should);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ9()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Must);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(Altfield, "qq")), Occur.Should);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FieldName, "xx")), Occur.MustNot);
        childLeft.Add(new TermQuery(new Term(FieldName, "w2")), Occur.Should);
        innerQuery.Add(childLeft.Build(), Occur.Should);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(Altfield, "w3")), Occur.Must);
        childRight.Add(new TermQuery(new Term(FieldName, "w4")), Occur.Must);
        innerQuery.Add(childRight.Build(), Occur.MustNot);
        outerQuery.Add(innerQuery.Build(), Occur.Should);
        Qtest(outerQuery.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQ10()
    {
        BooleanQuery.Builder outerQuery = new BooleanQuery.Builder();
        outerQuery.Add(new TermQuery(new Term(FieldName, "w1")), Occur.Must);
        BooleanQuery.Builder innerQuery = new BooleanQuery.Builder();
        innerQuery.Add(new TermQuery(new Term(Altfield, "qq")), Occur.Should);
        BooleanQuery.Builder childLeft = new BooleanQuery.Builder();
        childLeft.Add(new TermQuery(new Term(FieldName, "xx")), Occur.MustNot);
        childLeft.Add(new TermQuery(new Term(Altfield, "w2")), Occur.Should);
        innerQuery.Add(childLeft.Build(), Occur.Should);
        BooleanQuery.Builder childRight = new BooleanQuery.Builder();
        childRight.Add(new TermQuery(new Term(Altfield, "w3")), Occur.Must);
        childRight.Add(new TermQuery(new Term(FieldName, "w4")), Occur.Must);
        innerQuery.Add(childRight.Build(), Occur.MustNot);
        outerQuery.Add(innerQuery.Build(), Occur.Must);
        Qtest(outerQuery.Build(), new int[] { 1 });
    }

    public virtual void TestMultiFieldBQofPQ1()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(FieldName, "w1", "w2");
        query.Add(leftChild, Occur.Should);
        PhraseQuery rightChild = new PhraseQuery(Altfield, "w1", "w2");
        query.Add(rightChild, Occur.Should);
        Qtest(query.Build(), new int[] { 0 });
    }

    public virtual void TestMultiFieldBQofPQ2()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(FieldName, "w1", "w3");
        query.Add(leftChild, Occur.Should);
        PhraseQuery rightChild = new PhraseQuery(Altfield, "w1", "w3");
        query.Add(rightChild, Occur.Should);
        Qtest(query.Build(), new int[] { 1, 3 });
    }

    public virtual void TestMultiFieldBQofPQ3()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(1, FieldName, "w1", "w2");
        query.Add(leftChild, Occur.Should);
        PhraseQuery rightChild = new PhraseQuery(1, Altfield, "w1", "w2");
        query.Add(rightChild, Occur.Should);
        Qtest(query.Build(), new int[] { 0, 1, 2 });
    }

    public virtual void TestMultiFieldBQofPQ4()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(1, FieldName, "w2", "w3");
        query.Add(leftChild, Occur.Should);
        PhraseQuery rightChild = new PhraseQuery(1, Altfield, "w2", "w3");
        query.Add(rightChild, Occur.Should);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestMultiFieldBQofPQ5()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(1, FieldName, "w3", "w2");
        query.Add(leftChild, Occur.Should);
        PhraseQuery rightChild = new PhraseQuery(1, Altfield, "w3", "w2");
        query.Add(rightChild, Occur.Should);
        Qtest(query.Build(), new int[] { 1, 3 });
    }

    public virtual void TestMultiFieldBQofPQ6()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(2, FieldName, "w3", "w2");
        query.Add(leftChild, Occur.Should);
        PhraseQuery rightChild = new PhraseQuery(2, Altfield, "w3", "w2");
        query.Add(rightChild, Occur.Should);
        Qtest(query.Build(), new int[] { 0, 1, 3 });
    }

    public virtual void TestMultiFieldBQofPQ7()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        PhraseQuery leftChild = new PhraseQuery(3, FieldName, "w3", "w2");
        query.Add(leftChild, Occur.Should);
        PhraseQuery rightChild = new PhraseQuery(1, Altfield, "w3", "w2");
        query.Add(rightChild, Occur.Should);
        Qtest(query.Build(), new int[] { 0, 1, 2, 3 });
    }

    public virtual void TestSynonymQuery()
    {
        SynonymQuery query = new SynonymQuery.Builder(FieldName).AddTerm(new Term(FieldName, "w1")).AddTerm(new Term(FieldName, "w2")).Build();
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
