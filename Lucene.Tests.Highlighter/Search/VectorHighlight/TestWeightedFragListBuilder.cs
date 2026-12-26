using SubInfo = Lucene.Search.VectorHighlight.FieldFragList.WeightedFragInfo.SubInfo;
using WeightedFragInfo = Lucene.Search.VectorHighlight.FieldFragList.WeightedFragInfo;

namespace Lucene.Search.VectorHighlight;

public class TestWeightedFragListBuilder : AbstractTestCase
{
    public virtual void Test2WeightedFragList()
    {
        TestCase(PqF("the", "both"), 100, "subInfos=(theboth((195,203)))/0.8679108(149,249)", 0.8679108);
    }

    public virtual void Test2SubInfos()
    {
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(PqF("the", "both"), Occur.Must);
        query.Add(Tq("examples"), Occur.Must);

        TestCase(query.Build(), 1000, "subInfos=(examples((19,27))examples((66,74))theboth((195,203)))/1.8411169(0,1000)", 1.8411169);
    }

    private void TestCase(Query query, int fragCharSize, string expectedFragInfo, double expectedTotalSubInfoBoost)
    {
        MakeIndexLongMV();

        FieldQuery fq = new FieldQuery(query, true, true);
        FieldTermStack stack = new FieldTermStack(reader, 0, F, fq);
        FieldPhraseList fpl = new FieldPhraseList(stack, fq);
        WeightedFragListBuilder wflb = new WeightedFragListBuilder();
        FieldFragList ffl = wflb.CreateFieldFragList(fpl, fragCharSize);
        AssertEquals(1, ffl.FragInfos.Count);
        AssertEquals(expectedFragInfo, ffl.FragInfos[0].ToString());

        float totalSubInfoBoost = 0;
        foreach (WeightedFragInfo info in ffl.FragInfos)
        {
            foreach (SubInfo subInfo in info.SubInfos)
            {
                totalSubInfoBoost += subInfo.Boost;
            }
        }

        AssertEquals(expectedTotalSubInfoBoost, totalSubInfoBoost, .0000001);
    }
}
