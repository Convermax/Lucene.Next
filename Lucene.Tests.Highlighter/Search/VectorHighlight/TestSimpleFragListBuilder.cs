using Lucene.Index;

namespace Lucene.Search.VectorHighlight;

public class TestSimpleFragListBuilder : AbstractTestCase
{
    public virtual void TestNullFieldFragList()
    {
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "b c d"), 100);
        AssertEquals(0, ffl.FragInfos.Count);
    }

    public virtual void TestTooSmallFragSize()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () =>
        {
            SimpleFragListBuilder sflb = new SimpleFragListBuilder();
            sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "b c d"), sflb.minFragCharSize - 1);
        });
    }

    public virtual void TestSmallerFragSizeThanTermQuery()
    {
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "abcdefghijklmnopqrs")), "abcdefghijklmnopqrs"), sflb.minFragCharSize);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(abcdefghijklmnopqrs((0,19)))/1.0(0,19)", ffl.FragInfos[0].ToString());
    }

    public virtual void TestSmallerFragSizeThanPhraseQuery()
    {
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();

        PhraseQuery phraseQuery = new PhraseQuery(F, "abcdefgh", "jklmnopqrs");

        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(phraseQuery, "abcdefgh   jklmnopqrs"), sflb.minFragCharSize);
        AssertEquals(1, ffl.FragInfos.Count);
        if (Verbose)
            JavaSystem.Out.Println(ffl.FragInfos[0].ToString());
        AssertEquals("subInfos=(abcdefghjklmnopqrs((0,21)))/1.0(0,21)", ffl.FragInfos[0].ToString());
    }

    public virtual void Test1TermIndex()
    {
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "a"), 100);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(a((0,1)))/1.0(0,100)", ffl.FragInfos[0].ToString());
    }

    public virtual void Test2TermsIndex1Frag()
    {
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "a a"), 100);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(a((0,1))a((2,3)))/2.0(0,100)", ffl.FragInfos[0].ToString());

        ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "a b b b b b b b b a"), 20);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(a((0,1))a((18,19)))/2.0(0,20)", ffl.FragInfos[0].ToString());

        ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "b b b b a b b b b a"), 20);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(a((8,9))a((18,19)))/2.0(4,24)", ffl.FragInfos[0].ToString());
    }

    public virtual void Test2TermsIndex2Frags()
    {
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "a b b b b b b b b b b b b b a"), 20);
        AssertEquals(2, ffl.FragInfos.Count);
        AssertEquals("subInfos=(a((0,1)))/1.0(0,20)", ffl.FragInfos[0].ToString());
        AssertEquals("subInfos=(a((28,29)))/1.0(20,40)", ffl.FragInfos[1].ToString());

        ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "a b b b b b b b b b b b b a"), 20);
        AssertEquals(2, ffl.FragInfos.Count);
        AssertEquals("subInfos=(a((0,1)))/1.0(0,20)", ffl.FragInfos[0].ToString());
        AssertEquals("subInfos=(a((26,27)))/1.0(20,40)", ffl.FragInfos[1].ToString());

        ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "a b b b b b b b b b a"), 20);
        AssertEquals(2, ffl.FragInfos.Count);
        AssertEquals("subInfos=(a((0,1)))/1.0(0,20)", ffl.FragInfos[0].ToString());
        AssertEquals("subInfos=(a((20,21)))/1.0(20,40)", ffl.FragInfos[1].ToString());
    }

    public virtual void Test2TermsQuery()
    {
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();

        BooleanQuery.Builder booleanQuery = new BooleanQuery.Builder();
        booleanQuery.Add(new TermQuery(new Term(F, "a")), Occur.Should);
        booleanQuery.Add(new TermQuery(new Term(F, "b")), Occur.Should);

        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(booleanQuery.Build(), "c d e"), 20);
        AssertEquals(0, ffl.FragInfos.Count);

        ffl = sflb.CreateFieldFragList(Fpl(booleanQuery.Build(), "d b c"), 20);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(b((2,3)))/1.0(0,20)", ffl.FragInfos[0].ToString());

        ffl = sflb.CreateFieldFragList(Fpl(booleanQuery.Build(), "a b c"), 20);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(a((0,1))b((2,3)))/2.0(0,20)", ffl.FragInfos[0].ToString());
    }

    public virtual void TestPhraseQuery()
    {
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();

        PhraseQuery phraseQuery = new PhraseQuery(F, "a", "b");

        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(phraseQuery, "c d e"), 20);
        AssertEquals(0, ffl.FragInfos.Count);

        ffl = sflb.CreateFieldFragList(Fpl(phraseQuery, "a c b"), 20);
        AssertEquals(0, ffl.FragInfos.Count);

        ffl = sflb.CreateFieldFragList(Fpl(phraseQuery, "a b c"), 20);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(ab((0,3)))/1.0(0,20)", ffl.FragInfos[0].ToString());
    }

    public virtual void TestPhraseQuerySlop()
    {
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();

        PhraseQuery phraseQuery = new PhraseQuery(1, F, "a", "b");

        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(phraseQuery, "a c b"), 20);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(ab((0,1)(4,5)))/1.0(0,20)", ffl.FragInfos[0].ToString());
    }

    private FieldPhraseList Fpl(Query query, string indexValue)
    {
        Make1d1fIndex(indexValue);
        FieldQuery fq = new FieldQuery(query, true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        return new FieldPhraseList(stack, fq);
    }

    public virtual void Test1PhraseShortMV()
    {
        MakeIndexShortMV();

        FieldQuery fq = new FieldQuery(Tq("d"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(fpl, 100);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(d((9,10)))/1.0(0,100)", ffl.FragInfos[0].ToString());
    }

    public virtual void Test1PhraseLongMV()
    {
        MakeIndexLongMV();

        FieldQuery fq = new FieldQuery(PqF("search", "engines"), true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(fpl, 100);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(searchengines((102,116))searchengines((157,171)))/2.0(87,187)", ffl.FragInfos[0].ToString());
    }

    public virtual void Test1PhraseLongMVB()
    {
        MakeIndexLongMVB();

        FieldQuery fq = new FieldQuery(PqF("sp", "pe", "ee", "ed"), true, true); // "speed" -(2gram)-> "sp","pe","ee","ed"
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        SimpleFragListBuilder sflb = new SimpleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(fpl, 100);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(sppeeeed((88,93)))/1.0(41,141)", ffl.FragInfos[0].ToString());
    }
}
