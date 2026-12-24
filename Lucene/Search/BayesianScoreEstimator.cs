using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Estimates <see cref="BayesianScoreQuery"/> parameters (alpha, beta, base rate) from corpus statistics
/// via pseudo-query sampling.
/// </para>
/// <para>
/// The estimation algorithm:
/// </para>
/// <list type="number">
/// <item><description>Reservoir-sample terms from the target field's indexed vocabulary</description></item>
/// <item><description>Partition the sampled terms into pseudo-queries</description></item>
/// <item><description>Run each pseudo-query via BM25 and collect the score distribution</description></item>
/// <item><description>Estimate: beta = median(scores), alpha = 1 / std(scores)</description></item>
/// <item><description>Estimate base rate: mean fraction of documents scoring above the 95th percentile</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class BayesianScoreEstimator
{
    /// <summary>
    /// Estimated parameters for <see cref="BayesianScoreQuery"/>.
    /// </summary>
    public record Parameters(float alpha, float beta, float baseRate)
    {
    }

    private static readonly int DEFAULT_N_SAMPLES = 50;
    private static readonly int DEFAULT_TOKENS_PER_QUERY = 5;
    private static readonly double PERCENTILE_THRESHOLD = 0.95;
    private static readonly float BASE_RATE_MIN = 1E-6F;
    private static readonly float BASE_RATE_MAX = 0.5F;
    private BayesianScoreEstimator()
    {
    }

    /// <summary>
    /// Estimates BayesianScoreQuery parameters from the given index.
    /// </summary>
    /// <param name = "searcher">the index searcher to sample from</param>
    /// <param name = "field">the indexed text field to create pseudo-queries for</param>
    /// <param name = "nSamples">number of pseudo-queries to sample (default 50)</param>
    /// <param name = "tokensPerQuery">number of indexed terms per pseudo-query (default 5)</param>
    /// <param name = "seed">random seed for reproducible sampling</param>
    /// <returns>estimated alpha, beta, and base rate</returns>
    /// <exception cref = "IOException">if an I/O error occurs reading the index</exception>
    public static Parameters Estimate(IndexSearcher searcher, string field, int nSamples, int tokensPerQuery, int seed)
    {
        if (nSamples <= 0)
        {
            throw new ArgumentException("nSamples must be positive, got " + nSamples);
        }

        if (tokensPerQuery <= 0)
        {
            throw new ArgumentException("tokensPerQuery must be positive, got " + tokensPerQuery);
        }

        IndexReader reader = searcher.GetIndexReader();
        int maxDoc = reader.MaxDoc();
        if (maxDoc == 0)
        {
            return new Parameters(1.0F, 0.0F, 0.01F);
        }

        Random rng = new Random(seed);
        IList<BytesRef> sampledTerms = SampleVocabularyTerms(reader, field, checked(nSamples * tokensPerQuery), rng);
        if (sampledTerms.IsEmpty())
        {
            return new Parameters(1.0F, 0.0F, 0.01F);
        }

        // Create pseudo-queries from indexed vocabulary terms and collect scores.
        IList<float[]> allScoreArrays = new List<float[]>();
        IList<float> baseRateFractions = new List<float>();
        for (int loopoffset = 0; loopoffset < sampledTerms.Count; loopoffset += tokensPerQuery)
        {
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            int end = Math.Min(loopoffset + tokensPerQuery, sampledTerms.Count);
            for (int i = loopoffset; i < end; i++)
            {
                builder.Add(new TermQuery(new Term(field, sampledTerms[i])), BooleanClause.Occur.SHOULD);
            }

            Query pseudoQuery = builder.Build();
            // Collect all scores
            float[] scores = CollectScores(searcher, pseudoQuery, maxDoc);
            if (scores.Length == 0)
            {
                continue;
            }

            allScoreArrays.Add(scores);
            // Base rate: fraction of docs above 95th percentile
            float[] sorted = (float[])scores.Clone();
            Arrays.Sort(sorted);
            int pIdx = (int)(sorted.Length * PERCENTILE_THRESHOLD);
            pIdx = Math.Min(pIdx, sorted.Length - 1);
            float threshold = sorted[pIdx];
            int highCount = 0;
            foreach (float s in scores)
            {
                if (s >= threshold)
                {
                    highCount++;
                }
            }

            baseRateFractions.Add((float)highCount / maxDoc);
        }

        if (allScoreArrays.IsEmpty())
        {
            return new Parameters(1.0F, 0.0F, 0.01F);
        }

        // Flatten all scores for global statistics
        int totalScores = 0;
        foreach (float[] arr in allScoreArrays)
        {
            totalScores += arr.Length;
        }

        float[] allScores = new float[totalScores];
        int offset = 0;
        foreach (float[] arr in allScoreArrays)
        {
            Array.Copy(arr, 0, allScores, offset, arr.Length);
            offset += arr.Length;
        }

        // beta = median
        Arrays.Sort(allScores);
        float beta = allScores[allScores.Length / 2];
        // alpha = 1 / std
        double mean = 0;
        foreach (float s in allScores)
        {
            mean += s;
        }

        mean /= allScores.Length;
        double variance = 0;
        foreach (float s in allScores)
        {
            double diff = s - mean;
            variance += diff * diff;
        }

        variance /= allScores.Length;
        double std = Math.Sqrt(variance);
        float alpha = std > 0 ? (float)(1.0 / std) : 1.0F;
        // base rate = mean of per-query fractions, clamped
        float baseRate = 0;
        foreach (float f in baseRateFractions)
        {
            baseRate += f;
        }

        baseRate /= baseRateFractions.Count;
        baseRate = Math.Clamp(baseRate, BASE_RATE_MIN, BASE_RATE_MAX);
        return new Parameters(alpha, beta, baseRate);
    }

    /// <summary>
    /// Estimates parameters with default settings (50 samples, 5 tokens per query, seed 42).
    /// </summary>
    /// <param name = "searcher">the index searcher</param>
    /// <param name = "field">the text field</param>
    /// <returns>estimated parameters</returns>
    /// <exception cref = "IOException">if an I/O error occurs</exception>
    public static Parameters Estimate(IndexSearcher searcher, string field)
    {
        return Estimate(searcher, field, DEFAULT_N_SAMPLES, DEFAULT_TOKENS_PER_QUERY, 42);
    }

    internal static IList<BytesRef> SampleVocabularyTerms(IndexReader reader, string field, int sampleSize, Random rng)
    {
        Terms terms = MultiTerms.GetTerms(reader, field);
        if (terms == null)
        {
            return new List<BytesRef>();
        }

        IList<BytesRef> reservoir = new List<BytesRef>(sampleSize);
        TermsEnum termsEnum = terms.GetEnumerator();
        BytesRef term;
        long seen = 0;
        while ((term = termsEnum.Next()) != null)
        {
            seen++;
            if (reservoir.Count < sampleSize)
            {
                reservoir.Add(BytesRef.DeepCopyOf(term));
            }
            else
            {
                long replacement = NextLong(rng, seen);
                if (replacement < sampleSize)
                {
                    reservoir[(int)replacement] = BytesRef.DeepCopyOf(term);
                }
            }
        }

        return reservoir;
    }

    private static long NextLong(Random rng, long bound)
    {
        long bits;
        long value;
        do
        {
            bits = rng.NextLong() >>> 1;
            value = bits % bound;
        }
        while (bits - value + (bound - 1) < 0L);
        return value;
    }

    private static float[] CollectScores(IndexSearcher searcher, Query query, int maxDoc)
    {
        int topN = Math.Min(maxDoc, 10000);
        TopDocs topDocs = searcher.Search(query, topN);
        float[] scores = new float[topDocs.scoreDocs.Length];
        for (int i = 0; i < topDocs.scoreDocs.Length; i++)
        {
            scores[i] = topDocs.scoreDocs[i].score;
        }

        return scores;
    }
}
