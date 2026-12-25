using Lucene.Search.Similarities;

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
            return previousMappings.ComputeIfAbsent(field, (f) => knownSims[Math.Max(0, Math.Abs(perFieldSeed ^ f.HashCode())) % knownSims.Count]);
        }
    }

    // all the similarities that we rotate through
    /// <summary>
    /// The DFR basic models to test.
    /// </summary>
    private static readonly BasicModel[] BasicModels = new BasicModel[]
    {
        new BasicModelG(),
        new BasicModelIF(),
        new BasicModelIn(),
        new BasicModelIne()
    };
    /// <summary>
    /// The DFR aftereffects to test.
    /// </summary>
    private static readonly AfterEffect[] AfterEffects = new AfterEffect[]
    {
        new AfterEffectB(),
        new AfterEffectL()
    };
    /// <summary>
    /// The DFR normalizations to test.
    /// </summary>
    private static readonly Normalization[] Normalizations = new Normalization[]
    {
        new NormalizationH1(),
        new NormalizationH2(),
        new NormalizationH3(),
        new NormalizationZ()
    };
    /// <summary>
    /// The distributions for IB.
    /// </summary>
    private static readonly Distribution[] Distributions = new Distribution[]
    {
        new DistributionLL(),
        new DistributionSPL()
    };
    /// <summary>
    /// Lambdas for IB.
    /// </summary>
    private static readonly Lambda[] Lambdas = new Lambda[]
    {
        new LambdaDF(),
        new LambdaTTF()
    };
    /// <summary>
    /// Independence measures for DFI
    /// </summary>
    private static readonly Independence[] IndependenceMeasures = new Independence[]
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
        foreach (BasicModel basicModel in BasicModels)
        {
            foreach (AfterEffect afterEffect in AfterEffects)
            {
                foreach (Normalization normalization in Normalizations)
                {
                    allSims.Add(new DFRSimilarity(basicModel, afterEffect, normalization));
                }
            }
        }

        foreach (Distribution distribution in Distributions)
        {
            foreach (Lambda lambda in Lambdas)
            {
                foreach (Normalization normalization in Normalizations)
                {
                    allSims.Add(new IBSimilarity(distribution, lambda, normalization));
                }
            }
        }

        allSims.Add(new LMDirichletSimilarity());
        allSims.Add(new LMJelinekMercerSimilarity(0.1F));
        allSims.Add(new LMJelinekMercerSimilarity(0.7F));
        foreach (Independence independence in IndependenceMeasures)
        {
            allSims.Add(new DFISimilarity(independence));
        }
    }

    public override string ToString()
    {
        lock (this)
        {
            return "RandomSimilarity(queryNorm=" + shouldQueryNorm + "): " + JavaText.Format(previousMappings);
        }
    }
}
