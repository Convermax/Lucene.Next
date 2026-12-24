using J2N;
using Lucene.Search.Similarities;
using Lucene.Tests.Util;

namespace Lucene.Tests.Search.Similarities;

public class RandomSimilarity : PerFieldSimilarityWrapper
{
    private readonly IList<Similarity> knownSims;
    private readonly Dictionary<string, Similarity> previousMappings = new Dictionary<string, Similarity>();
    private readonly int perFieldSeed;
    private readonly bool shouldQueryNorm;
    public RandomSimilarity(Random random)
    {
        perFieldSeed = random.NextInt();
        shouldQueryNorm = random.NextBoolean();
        knownSims = new List<Similarity>(allSims);
        Collections.Shuffle(knownSims, random);
    }

    public override Similarity Get(string field)
    {
        lock (this)
        {
            if (Asserts.Enabled && !(field != null))
                throw new InvalidOperationException("field!=null");
            return previousMappings.ComputeIfAbsent(field, ((f) => knownSims[Math.Max(0, Math.Abs(perFieldSeed ^ TestUtil.StableHashCode(f))) % knownSims.Count]));
        }
    }

    // all the similarities that we rotate through
    /// <summary>
    /// The DFR basic models to test.
    /// </summary>
    private static readonly BasicModel[] BASIC_MODELS = new BasicModel[]
    {
        new BasicModelG(),
        new BasicModelIF(),
        new BasicModelIn(),
        new BasicModelIne()
    };
    /// <summary>
    /// The DFR aftereffects to test.
    /// </summary>
    private static readonly AfterEffect[] AFTER_EFFECTS = new AfterEffect[]
    {
        new AfterEffectB(),
        new AfterEffectL()
    };
    /// <summary>
    /// The DFR normalizations to test.
    /// </summary>
    private static readonly Normalization[] NORMALIZATIONS = new Normalization[]
    {
        new NormalizationH1(),
        new NormalizationH2(),
        new NormalizationH3(),
        new NormalizationZ()
    };
    /// <summary>
    /// The distributions for IB.
    /// </summary>
    private static readonly Distribution[] DISTRIBUTIONS = new Distribution[]
    {
        new DistributionLL(),
        new DistributionSPL()
    };
    /// <summary>
    /// Lambdas for IB.
    /// </summary>
    private static readonly Lambda[] LAMBDAS = new Lambda[]
    {
        new LambdaDF(),
        new LambdaTTF()
    };
    /// <summary>
    /// Independence measures for DFI
    /// </summary>
    private static readonly Independence[] INDEPENDENCE_MEASURES = new Independence[]
    {
        new IndependenceStandardized(),
        new IndependenceSaturated(),
        new IndependenceChiSquared()
    };
    private static readonly IList<Similarity> allSims;
    static RandomSimilarity()
    {
        allSims = new List<Similarity>();
        allSims.Add(new ClassicSimilarity());
        allSims.Add(new BM25Similarity());
        allSims.Add(new AxiomaticF1EXP());
        allSims.Add(new AxiomaticF1LOG());
        allSims.Add(new AxiomaticF2EXP());
        allSims.Add(new AxiomaticF2LOG());
        allSims.Add(new BooleanSimilarity());
        foreach (BasicModel basicModel in BASIC_MODELS)
        {
            foreach (AfterEffect afterEffect in AFTER_EFFECTS)
            {
                foreach (Normalization normalization in NORMALIZATIONS)
                {
                    allSims.Add(new DFRSimilarity(basicModel, afterEffect, normalization));
                }
            }
        }

        foreach (Distribution distribution in DISTRIBUTIONS)
        {
            foreach (Lambda lambda in LAMBDAS)
            {
                foreach (Normalization normalization in NORMALIZATIONS)
                {
                    allSims.Add(new IBSimilarity(distribution, lambda, normalization));
                }
            }
        }

        allSims.Add(new LMDirichletSimilarity());
        allSims.Add(new LMJelinekMercerSimilarity(0.1F));
        allSims.Add(new LMJelinekMercerSimilarity(0.7F));
        foreach (Independence independence in INDEPENDENCE_MEASURES)
        {
            allSims.Add(new DFISimilarity(independence));
        }
    }

    public override string ToString()
    {
        lock (this)
        {
            return "RandomSimilarity(queryNorm=" + shouldQueryNorm + "): " + previousMappings.ToString();
        }
    }
}
