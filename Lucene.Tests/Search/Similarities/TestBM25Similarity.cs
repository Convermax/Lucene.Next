using J2N;
using Lucene.Tests.Search.Similarities;

namespace Lucene.Search.Similarities;

public class TestBM25Similarity : BaseSimilarityTestCase
{
    public virtual void TestIllegalK1()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(float.PositiveInfinity, 0.75F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k1 value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(-1, 0.75F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k1 value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(float.NaN, 0.75F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k1 value"));
    }

    public virtual void TestIllegalK3()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, 0.75F, true, Float.POSITIVE_INFINITY);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k3 value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, 0.75F, true, Float.NEGATIVE_INFINITY);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k3 value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, 0.75F, true, Float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k3 value"));
    }

    public virtual void TestValidK3()
    {
        // negative k3 disables saturation — should be allowed
        BM25Similarity sim = new BM25Similarity(1.2F, 0.75F, true, -1F);
        AssertEquals(-1F, sim.GetK3(), 0F);
        // zero k3 — maximum saturation
        sim = new BM25Similarity(1.2F, 0.75F, true, 0F);
        AssertEquals(0F, sim.GetK3(), 0F);
        // typical k3 value
        sim = new BM25Similarity(1.2F, 0.75F, true, 8F);
        AssertEquals(8F, sim.GetK3(), 0F);
    }

    public virtual void TestIllegalB()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, 2F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal b value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, -1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal b value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, float.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal b value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new BM25Similarity(1.2F, float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal b value"));
    }

    protected override Similarity GetSimilarity(Random random)
    {
        // term frequency normalization parameter k1
        float k1;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                k1 = 0;
                break;
            case 1:
                // tiny value
                k1 = float.Epsilon;
                break;
            case 2:
                // maximum value
                // upper bounds on individual term's score is 43.262806 * (k1 + 1) * boost
                // we just limit the test to "reasonable" k1 values but don't enforce this anywhere.
                k1 = int.MaxValue;
                break;
            default:
                // random value
                k1 = int.MaxValue * random.NextFloat();
                break;
        }

        // length normalization parameter b [0 .. 1]
        float b;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                b = 0;
                break;
            case 1:
                // tiny value
                b = float.Epsilon;
                break;
            case 2:
                // maximum value
                b = 1;
                break;
            default:
                // random value
                b = random.NextFloat();
                break;
        }

        return new BM25Similarity(k1, b, true, random.NextBoolean() ? -1F : random.NextFloat() * 20F);
    }
}
