using Lucene.Tests.Search.Similarities;
using Lucene.Util;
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

namespace Lucene.Search.Similarities;
public class TestStableTflSimilarity : BaseSimilarityTestCase
{
    public virtual void TestIllegalK1()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new StableTflSimilarity(float.PositiveInfinity, 0.917F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k1 value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new StableTflSimilarity(-1, 0.917F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k1 value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new StableTflSimilarity(float.NaN, 0.917F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k1 value"));
    }

    public virtual void TestIllegalC()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new StableTflSimilarity(1.2F, float.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal c value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new StableTflSimilarity(1.2F, -1F);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal c value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new StableTflSimilarity(1.2F, float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal c value"));
    }

    public virtual void TestIllegalK3()
    {
        ArgumentException expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new StableTflSimilarity(1.2F, 0.917F, float.PositiveInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k3 value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new StableTflSimilarity(1.2F, 0.917F, float.NegativeInfinity);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k3 value"));
        expected = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new StableTflSimilarity(1.2F, 0.917F, float.NaN);
        }));
        AssertTrue(expected.GetMessage().Contains("illegal k3 value"));
    }

    public virtual void TestValidK3()
    {
        // negative k3 disables saturation — should be allowed
        StableTflSimilarity sim = new StableTflSimilarity(1.2F, 0.917F, -1F);
        AssertEquals(-1F, sim.GetK3(), 0F);

        // zero k3 — maximum saturation
        sim = new StableTflSimilarity(1.2F, 0.917F, 0F);
        AssertEquals(0F, sim.GetK3(), 0F);

        // typical k3 value
        sim = new StableTflSimilarity(1.2F, 0.917F, 8F);
        AssertEquals(8F, sim.GetK3(), 0F);
    }

    public virtual void TestComputeQueryTermWeight()
    {
        // negative k3 disables saturation: weight is the (linear) query term frequency
        StableTflSimilarity disabled = new StableTflSimilarity(1.2F, 0.917F, -1F);
        for (int qtf = 1; qtf <= 5; qtf++)
        {
            AssertEquals((float)(qtf), disabled.ComputeQueryTermWeight(qtf), 0F);
        }

        // k3 = 0 fully saturates: any positive frequency yields a weight of 1
        StableTflSimilarity saturated = new StableTflSimilarity(1.2F, 0.917F, 0F);
        for (int qtf = 1; qtf <= 5; qtf++)
        {
            AssertEquals(1F, saturated.ComputeQueryTermWeight(qtf), 0F);
        }

        // positive k3 saturates: ((k3 + 1) * qtf) / (k3 + qtf), monotonic but sub-linear
        float k3 = 8F;
        StableTflSimilarity sim = new StableTflSimilarity(1.2F, 0.917F, k3);
        float prev = 0F;
        for (int qtf = 1; qtf <= 10; qtf++)
        {
            float expected = ((k3 + 1F) * qtf) / (k3 + qtf);
            float weight = sim.ComputeQueryTermWeight(qtf);
            AssertEquals(expected, weight, 0F);
            AssertTrue("weight should not decrease as qtf increases", weight >= prev);
            AssertTrue("saturation should keep weight at or below linear", weight <= qtf);
            prev = weight;
        }
    }

    public virtual void TestValidParameters()
    {
        // boundary values: zero is allowed for both parameters
        StableTflSimilarity sim = new StableTflSimilarity(0F, 0F);
        AssertEquals(0F, sim.GetK1(), 0F);
        AssertEquals(0F, sim.GetC(), 0F);

        // typical values are returned as set
        sim = new StableTflSimilarity(1.5F, 0.9F, 8F);
        AssertEquals(1.5F, sim.GetK1(), 0F);
        AssertEquals(0.9F, sim.GetC(), 0F);
        AssertEquals(8F, sim.GetK3(), 0F);

        // the no-arg constructor uses the documented defaults
        StableTflSimilarity defaults = new StableTflSimilarity();
        AssertEquals(StableTflSimilarity.DEFAULT_K1, defaults.GetK1(), 0F);
        AssertEquals(StableTflSimilarity.DEFAULT_C, defaults.GetC(), 0F);
        AssertEquals(StableTflSimilarity.DEFAULT_K3, defaults.GetK3(), 0F);
    }

    public virtual void TestToString()
    {
        StableTflSimilarity sim = new StableTflSimilarity();
        AssertEquals("StableTflSimilarity(k1=1.2, c=0.917)", sim.ToString());

        // k3 is only rendered when saturation is enabled (non-negative)
        StableTflSimilarity withK3 = new StableTflSimilarity(1.2F, 0.917F, 8.0F);
        AssertEquals("StableTflSimilarity(k1=1.2, c=0.917, k3=8.0)", withK3.ToString());
    }

    /// <summary>
    /// Reproduces the canonical scoring example: term rarity is derived from the term length and the
    /// document length rather than from corpus statistics, so the supplied {@link FieldStats}/{@link
    /// TermStats} do not affect the score.
    /// </summary>
    public virtual void TestExplain()
    {
        StableTflSimilarity similarity = new StableTflSimilarity();
        FieldStats fieldStats = new FieldStats("field", 4, 4, 3003, 2000);
        TermStats termStats = new TermStats(new BytesRef("photosynthesis"), 3, 3);
        Similarity.SimScorer scorer = similarity.Scorer(1, fieldStats, termStats);
        int numTerms = 1000;
        long norm = SmallFloat.IntToByte4(numTerms);
        float score = scorer.Score(1, norm);
        AssertEquals(1.3955811F, score, 0F);
        Explanation explain = scorer.Explain(Explanation.Match(1, "freq"), norm);
        AssertEquals(score, explain.GetValue().FloatValue(), 0F);
        string explainString = "1.3955811 = score(freq=1), computed as boost * tr * tf from:\n"
            + "  1.0 = boost\n"
            + "  0.45454544 = tf, computed as freq / (freq + k1) from:\n"
            + "    1 = freq\n"
            + "    1.2 = k1, term saturation parameter\n"
            + "  3.0702786 = tr, term rarity, computed as log(1 + (1 - p + 0.05) / (p + 0.05)) from:\n"
            + "    0.001049047818598714 = p, probability that the term appears in the doc, computed as 1 - (1 - m * 2 ^ (-c * tl)) ^ dl from:\n"
            + "      0.00781 = m, multiplicative constant to term match probability\n"
            + "      0.917 = c, decaying constant for term length\n"
            + "      14.0 = tl, term length\n"
            + "      984.0 = dl, document length\n";
        AssertEquals(explainString, explain.ToString());
    }

    /// <summary>
    /// Multi-term queries sum the term rarity of each query term.
    /// </summary>
    public virtual void TestMultiTermExplain()
    {
        StableTflSimilarity similarity = new StableTflSimilarity();
        FieldStats fieldStats = new FieldStats("field", 4, 4, 3003, 2000);
        Similarity.SimScorer scorer = similarity.Scorer(1, fieldStats, new TermStats(new BytesRef("photosynthesis"), 3, 3), new TermStats(new BytesRef("chlorophyll"), 3, 3));
        long norm = SmallFloat.IntToByte4(1000);
        Explanation explain = scorer.Explain(Explanation.Match(1, "freq"), norm);

        // the combined term rarity must be the sum of the individual per-term rarities
        AssertTrue(explain.ToString().Contains("tr, term rarity, computed as the sum of:"));
        AssertEquals(scorer.Score(1, norm), explain.GetValue().FloatValue(), 0F);
    }

    /// <summary>
    /// A term that is not valid UTF-8 falls back to the default term length of 5 code points instead
    /// of throwing.
    /// </summary>
    public virtual void TestNonUtf8TermFallsBackToDefaultLength()
    {
        StableTflSimilarity similarity = new StableTflSimilarity();
        FieldStats fieldStats = new FieldStats("field", 4, 4, 3003, 2000);
        long norm = SmallFloat.IntToByte4(1000);

        // 0xFF is never a valid UTF-8 leading byte
        BytesRef invalidUtf8 = new BytesRef(new byte[] { (byte)(0xFF), (byte)(0xFF) });
        Similarity.SimScorer invalidScorer = similarity.Scorer(1, fieldStats, new TermStats(invalidUtf8, 3, 3));

        // "hello" has exactly 5 code points, the default term length for undecodable terms
        Similarity.SimScorer fiveCharScorer = similarity.Scorer(1, fieldStats, new TermStats(new BytesRef("hello"), 3, 3));
        AssertEquals(fiveCharScorer.Score(1, norm), invalidScorer.Score(1, norm), 0F);
    }

    /// <summary>
    /// Scores depend only on term length and document length, never on corpus statistics.
    /// </summary>
    public virtual void TestScoreIndependentOfCorpusStats()
    {
        StableTflSimilarity similarity = new StableTflSimilarity();
        BytesRef term = new BytesRef("photosynthesis");
        long norm = SmallFloat.IntToByte4(1000);
        Similarity.SimScorer sparse = similarity.Scorer(1, new FieldStats("field", 4, 4, 3003, 2000), new TermStats(term, 1, 1));
        Similarity.SimScorer dense = similarity.Scorer(1, new FieldStats("field", 1_000_000, 999_999, 123_456_789, 99_999_999), new TermStats(term, 999_999, 12_345_678));
        AssertEquals(sparse.Score(1, norm), dense.Score(1, norm), 0F);
    }

    /// <summary>
    /// A multi-term scorer's score equals the sum of the corresponding single-term scores (modulo
    /// float summation order).
    /// </summary>
    public virtual void TestMultiTermScoreIsSumOfSingleTermScores()
    {
        StableTflSimilarity similarity = new StableTflSimilarity();
        FieldStats fieldStats = new FieldStats("field", 4, 4, 3003, 2000);
        TermStats term1 = new TermStats(new BytesRef("photosynthesis"), 3, 3);
        TermStats term2 = new TermStats(new BytesRef("chlorophyll"), 3, 3);
        long norm = SmallFloat.IntToByte4(1000);
        float freq = 2;
        float combined = similarity.Scorer(1, fieldStats, term1, term2).Score(freq, norm);
        float sum = similarity.Scorer(1, fieldStats, term1).Score(freq, norm) + similarity.Scorer(1, fieldStats, term2).Score(freq, norm);
        AssertEquals(sum, combined, 1E-6F);
    }

    protected override Similarity GetSimilarity(Random random)
    {
        // term frequency saturation parameter k1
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
                k1 = int.MaxValue;
                break;
            default:
                // random value
                k1 = int.MaxValue * random.NextFloat();
                break;
        }

        // term length decay parameter c [0 .. infinity)
        float c;
        switch (random.NextInt(4))
        {
            case 0:
                // minimum value
                c = 0;
                break;
            case 1:
                // tiny value
                c = float.Epsilon;
                break;
            case 2:
                // large value
                c = int.MaxValue;
                break;
            default:
                // random value
                c = int.MaxValue * random.NextFloat();
                break;
        }

        // query-term saturation parameter k3: negative (disabled) or a finite non-negative value
        float k3 = random.NextBoolean() ? -1F : random.NextFloat() * 20F;
        return new StableTflSimilarity(k1, c, k3);
    }
}
