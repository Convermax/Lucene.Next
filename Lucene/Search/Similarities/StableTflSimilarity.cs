using Lucene.Util;

namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// StableTfl Similarity. A similarity algorithm that estimates term rarity based on term length and
/// document length, rather than relying on corpus-level statistics like document frequency.
/// </para>
/// <para>
/// Inspired by BM25, this similarity model replaces IDF with a synthetic function that increases
/// with term length (as a proxy for rarity) and adjusts based on document length.
/// </para>
/// <para>
/// Scoring formula:
/// </para>
/// <code>
/// tf = freq / (freq + k1)
/// p  = 1 - (1 - m * 2 ^ (-c * |t|)) ^ |d|
/// tr = log(1 + (1 - p + 0.05) / (p + 0.05))
/// score = boost * tr * tf
/// </code>
/// <para>
/// This similarity is parameterized by:
/// </para>
/// <list type="bullet">
/// <item><description><c>k1</c> - saturation parameter for term frequency</description></item>
/// <item><description><c>c</c> - decay constant controlling how term length impacts rarity</description></item>
/// <item><description><c>k3</c> - query-side saturation for repeated query terms (disabled by default)</description></item>
/// </list>
/// <para>
/// The constant <c>m</c> is fixed internally and controls the base term-match probability.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class StableTflSimilarity : Similarity
{
    /// <summary>
    /// Default k1 value used in Lucene's implementation of BM25.
    /// </summary>
    public const float DEFAULT_K1 = 1.2F;
    /// <summary>
    /// Empirical value of c derived from modeling term frequency in English corpuses.
    /// </summary>
    public const float DEFAULT_C = 0.917F;
    /// <summary>
    /// Default k3 value. A negative value disables query-term frequency saturation.
    /// </summary>
    public const float DEFAULT_K3 = -1F;
    /// <summary>
    /// Multiplicative constant to term matching probability. Non-adjustable by users.
    /// </summary>
    private const float M = 0.00781F;
    /// <summary>
    /// Default term length if term BytesRef can't be decoded with UTF_8. This is close to the average
    /// word length in English.
    /// </summary>
    private const float NON_UTF_8_DEFAULT_TERM_LENGTH = 5;
    /// <summary>
    /// Cache of decoded bytes.
    /// </summary>
    private static readonly float[] LENGTH_TABLE = new float[256];
    /// <summary>
    /// StableTFL with these default values:
    ///
    /// <list type="bullet">
    /// <item><description><c>k1 = 1.2</c></description></item>
    /// <item><description><c>c = 0.917</c></description></item>
    /// <item><description><c>k3 = -1</c> (query-term frequency saturation disabled)</description></item>
    /// </list>
    /// </summary>
    static StableTflSimilarity()
    {
        for (int i = 0; i < 256; i++)
        {
            LENGTH_TABLE[i] = SmallFloat.Byte4ToInt((byte)i);
        }
    }

    /// <summary>
    /// Controls non-linear term frequency normalization (saturation).
    /// </summary>
    private readonly float k1;
    /// <summary>
    /// Controls how much term length affects term rarity.
    /// </summary>
    private readonly float c;
    /// <summary>
    /// Controls query-side term frequency saturation. A negative value disables saturation (linear
    /// behavior).
    /// </summary>
    private readonly float k3;
    /// <summary>
    /// StableTFL with the supplied parameter values.
    /// </summary>
    /// <param name="k1">Controls non-linear term frequency normalization (saturation).</param>
    /// <param name="c">Controls how much term length affects term rarity (decay constant).</param>
    /// <param name="k3">Controls query-side term frequency saturation. When duplicate terms appear in a
    ///     query, their boost is computed as ((k3 + 1) * qtf) / (k3 + qtf) instead of linear summing.
    ///     A negative value disables saturation (linear behavior). Common values are 7 or 8.</param>
    /// <exception cref="ArgumentException">if <c>k1</c> is infinite or negative</exception>
    /// <exception cref="ArgumentException">if <c>c</c> is infinite or negative</exception>
    /// <exception cref="ArgumentException">if <c>k3</c> is infinite</exception>
    public StableTflSimilarity(float k1, float c, float k3)
    {
        if (float.IsFinite(k1) == false || k1 < 0)
        {
            throw new ArgumentException("illegal k1 value: " + JavaText.Format(k1) + ", must be a non-negative finite value");
        }

        if (float.IsFinite(c) == false || c < 0)
        {
            throw new ArgumentException("illegal c value: " + JavaText.Format(c) + ", must be a non-negative finite value");
        }

        if (float.IsFinite(k3) == false)
        {
            throw new ArgumentException("illegal k3 value: " + JavaText.Format(k3) + ", must be a finite value (negative to disable)");
        }

        this.k1 = k1;
        this.c = c;
        this.k3 = k3;
    }

    /// <summary>
    /// StableTFL with the supplied parameter values and query-term frequency saturation disabled.
    /// </summary>
    /// <param name="k1">Controls non-linear term frequency normalization (saturation).</param>
    /// <param name="c">Controls how much term length affects term rarity (decay constant).</param>
    /// <exception cref="ArgumentException">if <c>k1</c> is infinite or negative</exception>
    /// <exception cref="ArgumentException">if <c>c</c> is infinite or negative</exception>
    public StableTflSimilarity(float k1, float c) : this(k1, c, DEFAULT_K3)
    {
    }

    /// <summary>
    /// StableTFL with these default values:
    ///
    /// <list type="bullet">
    /// <item><description><c>k1 = 1.2</c></description></item>
    /// <item><description><c>c = 0.917</c></description></item>
    /// <item><description><c>k3 = -1</c> (query-term frequency saturation disabled)</description></item>
    /// </list>
    /// </summary>
    public StableTflSimilarity() : this(DEFAULT_K1, DEFAULT_C, DEFAULT_K3)
    {
    }

    /// <summary>
    /// Computes the query-term weight using the same k3 saturation formula as BM25: ((k3 + 1) * qtf) /
    /// (k3 + qtf). When k3 is negative (disabled), falls back to linear weighting where the weight
    /// equals the query term frequency.
    /// </summary>
    public override float ComputeQueryTermWeight(int queryTermFrequency)
    {
        if (k3 < 0)
        {
            return (float)queryTermFrequency;
        }

        return ((k3 + 1F) * queryTermFrequency) / (k3 + queryTermFrequency);
    }

    /// <summary>
    /// Implemented as <c>log(1 + (1 - p + 0.05)/(p + 0.05))</c>, where <c>p = 1 - (1 - m * 2 ^ (-c * termLength)) ^ docLength</c>
    /// </summary>
    private float Tr(float termLength, float docLength)
    {
        // The probability that a term is present in a document with length docLength.
        double p = (1 - Math.Pow(1 - M * Math.Pow(2, -c * termLength), docLength));
        return (float)Math.Log(1 + (1 - p + 0.05D) / (p + 0.05D));
    }

    /// <summary>
    /// Returns the number of code points in this UTF8 sequence. If invalid codepoint header byte
    /// occurs or the content is prematurely truncated, return NON_UTF_8_DEFAULT_TERM_LENGTH.
    /// </summary>
    private static float GetTermLength(BytesRef termText)
    {
        try
        {
            return UnicodeUtil.CodePointCount(termText);
        }
        catch (ArgumentException)
        {
            return NON_UTF_8_DEFAULT_TERM_LENGTH;
        }
    }

    public sealed override Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        float[] cache = new float[256];
        float[] termLengths = new float[termStats.Length];
        for (int i = 0; i < termStats.Length; i++)
        {
            float termLength = GetTermLength(termStats[i].term);
            termLengths[i] = termLength;
            for (int j = 0; j < cache.Length; j++)
            {
                float docLength = LENGTH_TABLE[j];
                cache[j] += Tr(termLength, docLength);
            }
        }

        // Fold the constant boost into the per-doc-length cache so score() doesn't repeat this
        // multiply for every scored document.
        for (int j = 0; j < cache.Length; j++)
        {
            cache[j] *= boost;
        }

        return new TflScorer(boost, k1, c, termLengths, cache);
    }

    private class TflScorer : Similarity.SimScorer
    {
        private readonly float boost;
        private readonly float k1;
        private readonly float c;
        /// <summary>
        /// termLengths[i] stores the decoded UTF-8 term length (in code points) of the i-th query term.
        /// </summary>
        private readonly float[] termLengths;
        /// <summary>
        /// cache[i] stores the precomputed weight (boost times the summed term rarity (tr) of all query
        /// terms) for a specific document length (LENGTH_TABLE[i]).
        /// </summary>
        private readonly float[] cache;
        internal TflScorer(float boost, float k1, float c, float[] termLengths, float[] cache)
        {
            this.boost = boost;
            this.k1 = k1;
            this.c = c;
            this.termLengths = termLengths;
            this.cache = cache;
        }

        public override float Score(float freq, long encodedNorm)
        {
            // In order to guarantee monotonicity with freq without promoting to doubles, we rewrite
            // freq / (freq + k1) to 1 - 1 / (1 + freq / k1).
            // freq / k1 is guaranteed to be monotonic. And then monotonicity is preserved through
            // composition via x -> 1 + x and x -> 1 - 1 / x.
            // Finally, we expand weight * (1 - 1 / (1 + freq / k1)) to
            // weight - weight / (1 + freq / k1), which runs slightly faster.
            float weight = cache[((byte)encodedNorm) & 0xFF];
            return weight - weight / (1 + freq / k1);
        }

        public override IBulkSimScorer AsBulkSimScorer()
        {
            return new AnonymousBulkSimScorer(this);
        }

        private sealed class AnonymousBulkSimScorer : IBulkSimScorer
        {
            private float[] weights = new float[0];
            public void Score(int size, float[] freqs, long[] norms, float[] scores)
            {
                if (weights.Length < size)
                {
                    weights = new float[ArrayUtil.Oversize(size, sizeof(float))];
                }

                // Scalar gather of the per-doc-length weight (boost * tr); this lookup can't vectorize.
                for (int i = 0; i < size; ++i)
                {
                    weights[i] = this.pclass.cache[((byte)norms[i]) & 0xFF];
                }

                // This loop auto-vectorizes. Kept bit-identical to score() so asBulkSimScorer() agrees.
                for (int i = 0; i < size; ++i)
                {
                    scores[i] = weights[i] - weights[i] / (1F + freqs[i] / this.pclass.k1);
                }
            }

            private readonly TflScorer pclass;
            public AnonymousBulkSimScorer(TflScorer pclass)
            {
                this.pclass = pclass;
            }
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            IList<Explanation> subs = new List<Explanation>();
            subs.Add(Explanation.Match(boost, "boost"));
            subs.Add(ExplainTF(freq));
            subs.Add(ExplainTR(termLengths, norm));
            float weight = cache[((byte)norm) & 0xFF];
            return Explanation.Match(weight - weight / (1F + freq.GetValue().FloatValue() / k1), "score(freq=" + freq.GetValue() + "), computed as boost * tr * tf from:", subs);
        }

        private Explanation ExplainTR(float termLength, long norm)
        {
            float docLength = LENGTH_TABLE[((byte)norm) & 0xff];
            IList<Explanation> subs = new List<Explanation>(ExplainTrConstantFactors());
            subs.Add(Explanation.Match(termLength, "tl, term length"));
            subs.Add(Explanation.Match(docLength, "dl, document length"));

            // The probability that a term is present in a document with length docLength.
            double p = (1 - Math.Pow(1 - M * Math.Pow(2, -c * termLength), docLength));
            Explanation probExplanation = Explanation.Match(p, "p, probability that the term appears in the doc, " + "computed as 1 - (1 - m * 2 ^ (-c * tl)) ^ dl from:", subs);
            float tr = (float)Math.Log(1 + (1 - p + 0.05D) / (p + 0.05D));
            return Explanation.Match(tr, "tr, term rarity, computed as log(1 + (1 - p + 0.05) / (p + 0.05)) from:", probExplanation);
        }

        private Explanation ExplainTR(float[] termLengths, long norm)
        {
            if (termLengths.Length == 1)
            {
                return ExplainTR(termLengths[0], norm);
            }

            double tr = 0D;
            IList<Explanation> details = new List<Explanation>();
            foreach (float termLength in termLengths)
            {
                Explanation trExplain = ExplainTR(termLength, norm);
                details.Add(trExplain);
                tr += trExplain.GetValue().FloatValue();
            }

            return Explanation.Match(tr, "tr, term rarity, computed as the sum of:", details);
        }

        private IList<Explanation> ExplainTrConstantFactors()
        {
            return ListUtils.Of(Explanation.Match(M, "m, multiplicative constant to term match probability"), Explanation.Match(c, "c, decaying constant for term length"));
        }

        private Explanation ExplainTF(Explanation freq)
        {
            IList<Explanation> subs = ListUtils.Of(freq, Explanation.Match(k1, "k1, term saturation parameter"));
            return Explanation.Match(1F - 1F / (1 + freq.GetValue().FloatValue() / k1), "tf, computed as freq / (freq + k1) from:", subs);
        }
    }

    /// <summary>
    /// Returns the <c>k1</c> parameter.
    /// </summary>
    /// <seealso cref="StableTflSimilarity(float, float)"/>
    public float GetK1()
    {
        return k1;
    }

    /// <summary>
    /// Returns the <c>c</c> parameter.
    /// </summary>
    /// <seealso cref="StableTflSimilarity(float, float)"/>
    public float GetC()
    {
        return c;
    }

    /// <summary>
    /// Returns the <c>k3</c> parameter for query-side term frequency saturation. A negative
    /// value means saturation is disabled.
    /// </summary>
    public float GetK3()
    {
        return k3;
    }

    public override string ToString()
    {
        return "StableTflSimilarity(k1=" + JavaText.Format(k1) + ", c=" + JavaText.Format(c) + (k3 >= 0 ? ", k3=" + JavaText.Format(k3) : "") + ")";
    }
}
