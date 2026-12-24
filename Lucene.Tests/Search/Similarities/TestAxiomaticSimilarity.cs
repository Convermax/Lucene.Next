using J2N;
using Lucene.Tests.Util;

namespace Lucene.Search.Similarities;

public class TestAxiomaticSimilarity : LuceneTestCase
{
    public virtual void TestIllegalS()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(float.PositiveInfinity, 0.1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal s value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(-1, 0.1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal s value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(float.NaN, 0.1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal s value"));
    }

    public virtual void TestIllegalK()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(0.35F, 2F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(0.35F, -1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(0.35F, float.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(0.35F, float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k value"));
    }

    public virtual void TestIllegalQL()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF3EXP(0.35F, -1);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal query length value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new AxiomaticF2EXP(0.35F, int.MaxValue + 1f);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k value"));
    }
}
