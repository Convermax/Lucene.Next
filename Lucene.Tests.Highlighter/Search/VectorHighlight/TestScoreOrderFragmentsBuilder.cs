using Lucene.Index;

namespace Lucene.Search.VectorHighlight;

public class TestScoreOrderFragmentsBuilder : AbstractTestCase
{
    public virtual void Test3Frags()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term(F, "a")), Occur.Should);
        query.Add(new TermQuery(new Term(F, "c")), Occur.Should);

        FieldFragList ffl = Ffl(query.Build(), "a b b b b b b b b b b b a b a b b b b b c a a b b");
        ScoreOrderFragmentsBuilder sofb = new ScoreOrderFragmentsBuilder();
        string[] f = sofb.CreateFragments(reader, 0, F, ffl, 3);
        AssertEquals(3, f.Length);
        // check score order
        AssertEquals("<b>c</b> <b>a</b> <b>a</b> b b", f[0]);
        AssertEquals("b b <b>a</b> b <b>a</b> b b b b b c", f[1]);
        AssertEquals("<b>a</b> b b b b b b b b b b", f[2]);
    }

    private FieldFragList Ffl(Query query, string indexValue)
    {
        Make1d1fIndex(indexValue);
        FieldQuery fq = new FieldQuery(query, true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        return new SimpleFragListBuilder().CreateFieldFragList(fpl, 20);
    }
}
