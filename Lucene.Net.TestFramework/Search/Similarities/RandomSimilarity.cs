using Org.Apache.Lucene.Search.Similarities;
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

namespace Org.Apache.Lucene.Tests.Search.Similarities;
public class RandomSimilarity : PerFieldSimilarityWrapper
{
    internal readonly BM25Similarity defaultSim = new BM25Similarity();
    internal readonly IList<Similarity> knownSims;
    internal Dictionary<string, Similarity> previousMappings = new Dictionary();
    internal readonly int perFieldSeed;
    internal readonly bool shouldQueryNorm;
    public RandomSimilarity(Random random)
    {
        perFieldSeed = random.NextInt();
        shouldQueryNorm = random.NextBoolean();
        knownSims = new List(allSims);
        Collections.Shuffle(knownSims, random);
    }

    public override Similarity Get(string field)
    {
        lock (this)
        {
            if (!(field != null))
                Debug.Fail("field!=null");
            Similarity sim = previousMappings[field];
            if (sim == null)
            {
                sim = knownSims[Math.Max(0, Math.Abs(perFieldSeed ^ field.GetHashCode())) % knownSims.Count];
                previousMappings.Put(field, sim);
            }

            return sim;
        }
    }

    // all the similarities that we rotate through
    /// <summary>
    /// The DFR basic models to test.
    /// </summary>
    internal static BasicModel[] BASIC_MODELS = new[]
    {
        new BasicModelG(),
        new BasicModelIF(),
        new BasicModelIn(),
        new BasicModelIne()
    };
    /// <summary>
    /// The DFR aftereffects to test.
    /// </summary>
    internal static AfterEffect[] AFTER_EFFECTS = new[]
    {
        new AfterEffectB(),
        new AfterEffectL()
    };
    /// <summary>
    /// The DFR normalizations to test.
    /// </summary>
    internal static Normalization[] NORMALIZATIONS = new[]
    {
        new NormalizationH1(),
        new NormalizationH2(),
        new NormalizationH3(),
        new NormalizationZ()
    };
    /// <summary>
    /// The distributions for IB.
    /// </summary>
    internal static Distribution[] DISTRIBUTIONS = new[]
    {
        new DistributionLL(),
        new DistributionSPL()
    };
    /// <summary>
    /// Lambdas for IB.
    /// </summary>
    internal static Lambda[] LAMBDAS = new[]
    {
        new LambdaDF(),
        new LambdaTTF()
    };
    /// <summary>
    /// Independence measures for DFI
    /// </summary>
    internal static Independence[] INDEPENDENCE_MEASURES = new[]
    {
        new IndependenceStandardized(),
        new IndependenceSaturated(),
        new IndependenceChiSquared()
    };
    internal static IList<Similarity> allSims;
    static RandomSimilarity()
    {
        allSims = new List();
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