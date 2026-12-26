using Lucene.Index;

namespace Lucene.Search.VectorHighlight;

public class TestSingleFragListBuilder : AbstractTestCase
{
    public virtual void TestNullFieldFragList()
    {
        SingleFragListBuilder sflb = new SingleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "b c d"), 100);
        AssertEquals(0, ffl.FragInfos.Count);
    }

    public virtual void TestShortFieldFragList()
    {
        SingleFragListBuilder sflb = new SingleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "a b c d"), 100);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(a((0,1)))/1.0(0,2147483647)", ffl.FragInfos[0].ToString());
    }

    public virtual void TestLongFieldFragList()
    {
        SingleFragListBuilder sflb = new SingleFragListBuilder();
        FieldFragList ffl = sflb.CreateFieldFragList(Fpl(new TermQuery(new Term(F, "a")), "a b c d", "a b c d e f g h i", "j k l m n o p q r s t u v w x y z a b c", "d e f g"), 100);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals("subInfos=(a((0,1))a((8,9))a((60,61)))/3.0(0,2147483647)", ffl.FragInfos[0].ToString());
    }

    private FieldPhraseList Fpl(Query query, params string[] indexValues)
    {
        Make1dmfIndex(indexValues);
        FieldQuery fq = new FieldQuery(query, true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        return new FieldPhraseList(stack, fq);
    }
}
