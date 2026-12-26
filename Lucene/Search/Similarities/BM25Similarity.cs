using System.Numerics;
using Lucene.Util;

namespace Lucene.Search.Similarities;

/// <summary>
/// BM25 Similarity. Introduced in Stephen E. Robertson, Steve Walker, Susan Jones, Micheline
/// Hancock-Beaulieu, and Mike Gatford. Okapi at TREC-3. In Proceedings of the Third <b>T</b>ext
/// <b>RE</b>trieval <b>C</b>onference (TREC 1994). Gaithersburg, USA, November 1994.
/// </summary>
public class BM25Similarity : Similarity
{
    private readonly float k1;
    private readonly float b;
    private readonly float k3;
    /// <summary>
    /// BM25 with the supplied parameter values.
    /// </summary>
    /// <param name="k1">Controls non-linear term frequency normalization (saturation).</param>
    /// <param name="b">Controls to what degree document length normalizes tf values.</param>
    /// <param name="discountOverlaps">True if overlap tokens (tokens with a position of increment of zero)
    ///     are discounted from the document's length.</param>
    /// <param name="k3">Controls query-side term frequency saturation. When duplicate terms appear in a
    ///     query, their boost is computed as ((k3 + 1) * qtf) / (k3 + qtf) instead of linear summing.
    ///     A negative value disables saturation (linear behavior). Common values are 7 or 8.</param>
    /// <exception cref="ArgumentException">if <c>k1</c> is infinite or negative</exception>
    /// <exception cref="ArgumentException">if <c>b</c> is not within the range <c>[0..1]</c></exception>
    /// <exception cref="ArgumentException">if <c>k3</c> is NaN or infinite</exception>
    public BM25Similarity(float k1, float b, bool discountOverlaps, float k3) : base(discountOverlaps)
    {
        if (float.IsFinite(k1) == false || k1 < 0)
        {
            throw new ArgumentException("illegal k1 value: " + k1 + ", must be a non-negative finite value");
        }

        if (float.IsNaN(b) || b < 0 || b > 1)
        {
            throw new ArgumentException("illegal b value: " + b + ", must be between 0 and 1");
        }

        if (float.IsNaN(k3) || float.IsInfinity(k3))
        {
            throw new ArgumentException("illegal k3 value: " + k3 + ", must be a finite value (negative to disable)");
        }

        this.k1 = k1;
        this.b = b;
        this.k3 = k3;
    }

    /// <summary>
    /// BM25 with the supplied parameter values.
    /// </summary>
    /// <param name="k1">Controls non-linear term frequency normalization (saturation).</param>
    /// <param name="b">Controls to what degree document length normalizes tf values.</param>
    /// <param name="discountOverlaps">True if overlap tokens (tokens with a position of increment of zero)
    ///     are discounted from the document's length.</param>
    /// <exception cref="ArgumentException">if <c>k1</c> is infinite or negative, or if <c>b</c> is not
    ///     within the range <c>[0..1]</c></exception>
    public BM25Similarity(float k1, float b, bool discountOverlaps) : this(k1, b, discountOverlaps, -1F)
    {
    }

    /// <summary>
    /// BM25 with the supplied parameter values.
    /// </summary>
    /// <param name="k1">Controls non-linear term frequency normalization (saturation).</param>
    /// <param name="b">Controls to what degree document length normalizes tf values.</param>
    /// <exception cref="ArgumentException">if <c>k1</c> is infinite or negative, or if <c>b</c> is not
    ///     within the range <c>[0..1]</c></exception>
    public BM25Similarity(float k1, float b) : this(k1, b, true, -1F)
    {
    }

    /// <summary>
    /// BM25 with these default values:
    ///
    /// <list type="bullet">
    /// <item><description><c>k1 = 1.2</c></description></item>
    /// <item><description><c>b = 0.75</c></description></item>
    /// </list>
    ///
    /// and the supplied parameter value:
    /// </summary>
    /// <param name="discountOverlaps">True if overlap tokens (tokens with a position of increment of zero)
    ///     are discounted from the document's length.</param>
    public BM25Similarity(bool discountOverlaps) : this(1.2F, 0.75F, discountOverlaps, -1F)
    {
    }

    /// <summary>
    /// BM25 with these default values:
    ///
    /// <list type="bullet">
    /// <item><description><c>k1 = 1.2</c></description></item>
    /// <item><description><c>b = 0.75</c></description></item>
    /// <item><description><c>discountOverlaps = true</c></description></item>
    /// </list>
    /// </summary>
    public BM25Similarity() : this(1.2F, 0.75F, true, -1F)
    {
    }

    /// <summary>
    /// Computes the query-term weight using BM25's k3 saturation formula: ((k3 + 1) * qtf) / (k3 +
    /// qtf). When k3 is negative (disabled), falls back to linear weighting where the weight equals
    /// the query term frequency.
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
    /// Implemented as <c>log(1 + (docCount - docFreq + 0.5)/(docFreq + 0.5))</c>.
    /// </summary>
    protected virtual float Idf(long docFreq, long docCount)
    {
        return (float)Math.Log(1 + (docCount - docFreq + 0.5D) / (docFreq + 0.5D));
    }

    /// <summary>
    /// The default implementation computes the average as <c>sumTotalTermFreq / docCount</c>
    /// </summary>
    protected virtual float AvgFieldLength(FieldStats fieldStats)
    {
        return (float)(fieldStats.SumTotalTermFreq / (double)fieldStats.DocCount);
    }

    /// <summary>
    /// Cache of decoded bytes.
    /// </summary>
    private static readonly float[] LengthTable = new float[256];
    /// <summary>
    /// BM25 with these default values:
    ///
    /// <list type="bullet">
    /// <item><description><c>k1 = 1.2</c></description></item>
    /// <item><description><c>b = 0.75</c></description></item>
    /// <item><description><c>discountOverlaps = true</c></description></item>
    /// </list>
    /// </summary>
    static BM25Similarity()
    {
        for (int i = 0; i < 256; i++)
        {
            LengthTable[i] = SmallFloat.Byte4ToInt((byte)i);
        }
    }

    /// <summary>
    /// <para>
    /// Computes a score factor for a simple term and returns an explanation for that score factor.
    /// </para>
    /// <para>
    /// The default implementation uses:
    /// </para>
    /// <code>
    /// idf(docFreq, docCount);
    /// </code>
    /// <para>
    /// Note that <c>FieldStats.DocCount</c> is used instead of IndexReader#numDocs() because also <c>TermStats.DocFreq</c> is used, and when the latter is inaccurate, so is <c>FieldStats.DocCount</c>, and in the same direction. In addition, <c>FieldStats.DocCount</c>
    /// does not skew when fields are sparse.
    /// </para>
    /// </summary>
    /// <param name="fieldStats">field-level statistics</param>
    /// <param name="termStats">term-level statistics for the term</param>
    /// <returns>an <see cref="Lucene.Search.Explanation"/> that includes both an idf score factor and an explanation for
    /// the     term.</returns>
    public virtual Explanation IdfExplain(FieldStats fieldStats, TermStats termStats)
    {
        long df = termStats.DocFreq;
        long docCount = fieldStats.DocCount;
        float idf = Idf(df, docCount);
        return Explanation.Match(idf, "idf, computed as log(1 + (N - n + 0.5) / (n + 0.5)) from:", Explanation.Match(df, "n, number of documents containing term"), Explanation.Match(docCount, "N, total number of documents with field"));
    }

    /// <summary>
    /// <para>
    /// Computes a score factor for a phrase.
    /// </para>
    /// <para>
    /// The default implementation sums the idf factor for each term in the phrase.
    /// </para>
    /// </summary>
    /// <param name="fieldStats">field-level statistics</param>
    /// <param name="termStats">term-level statistics for the terms in the phrase</param>
    /// <returns>an <see cref="Lucene.Search.Explanation"/> that includes both an idf score factor for the phrase and an
    ///     explanation for each term.</returns>
    public virtual Explanation IdfExplain(FieldStats fieldStats, TermStats[] termStats)
    {
        // sum into a double before casting into a float
        double idf = 0D;
        IList<Explanation> details = new List<Explanation>();
        foreach (TermStats stat in termStats)
        {
            Explanation idfExplain = IdfExplain(fieldStats, stat);
            details.Add(idfExplain);
            idf += idfExplain.Value.FloatValue;
        }

        return Explanation.Match((float)idf, "idf, sum of:", details);
    }

    public override Similarity.SimScorer GetScorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        Explanation idf = termStats.Length == 1 ? IdfExplain(fieldStats, termStats[0]) : IdfExplain(fieldStats, termStats);
        float avgdl = AvgFieldLength(fieldStats);
        return new BM25Scorer(boost, k1, b, idf, avgdl, NormInverses(avgdl));
    }

    /// <summary>
    /// Java computes these 256 numbers for every word of every query. They depend on the average length alone, so those of the last few fields are kept.
    /// </summary>
    private float[] NormInverses(float avgdl)
    {
        ref KnownLength slot = ref knownLengths[(uint)BitConverter.SingleToInt32Bits(avgdl) * 2654435769 >> 29];
        KnownLength known = slot;
        if (known == null || known.Avgdl != avgdl)
        {
            float[] cache = new float[256];
            for (int i = 0; i < cache.Length; i++)
            {
                cache[i] = 1F / (k1 * ((1 - b) + b * LengthTable[i] / avgdl));
            }

            slot = known = new KnownLength(avgdl, cache);
        }

        return known.NormInverses;
    }

    private sealed record KnownLength(float Avgdl, float[] NormInverses);

    private readonly KnownLength[] knownLengths = new KnownLength[8];

    /// <summary>
    /// Field statistics for the BM25 model.
    /// </summary>
    internal sealed class BM25Scorer : Similarity.SimScorer
    {
        /// <summary>
        /// query boost
        /// </summary>
        private readonly float boost;
        /// <summary>
        /// k1 value for scale factor
        /// </summary>
        private readonly float k1;
        /// <summary>
        /// b value for length normalization impact
        /// </summary>
        private readonly float b;
        /// <summary>
        /// BM25's idf
        /// </summary>
        private readonly Explanation idf;
        /// <summary>
        /// The average document length.
        /// </summary>
        private readonly float avgdl;
        /// <summary>
        /// precomputed norm[256] with k1 * ((1 - b) + b * dl / avgdl)
        /// </summary>
        private readonly float[] cache;
        /// <summary>
        /// weight (idf * boost)
        /// </summary>
        private readonly float weight;
        internal BM25Scorer(float boost, float k1, float b, Explanation idf, float avgdl, float[] cache)
        {
            this.boost = boost;
            this.idf = idf;
            this.avgdl = avgdl;
            this.k1 = k1;
            this.b = b;
            this.cache = cache;
            this.weight = boost * idf.Value.FloatValue;
        }

        internal float[] NormInverses => cache;

        /// <summary>
        /// Turns frequencies into scores, for documents of which the inverse norms are known.
        /// </summary>
        internal void Score(Span<float> freqs, ReadOnlySpan<float> normInverses)
        {
            int i = 0;
            Vector<float> weights = new Vector<float>(weight);
            for (; i <= freqs.Length - Vector<float>.Count; i += Vector<float>.Count)
            {
                (weights - weights / (Vector<float>.One + new Vector<float>(freqs.Slice(i)) * new Vector<float>(normInverses.Slice(i)))).CopyTo(freqs.Slice(i));
            }

            for (; i < freqs.Length; i++)
            {
                freqs[i] = DoScore(freqs[i], normInverses[i]);
            }
        }

        private float DoScore(float freq, float normInverse)
        {
            // In order to guarantee monotonicity with both freq and norm without
            // promoting to doubles, we rewrite freq / (freq + norm) to
            // 1 - 1 / (1 + freq * 1/norm).
            // freq * 1/norm is guaranteed to be monotonic for both freq and norm due
            // to the fact that multiplication and division round to the nearest
            // float. And then monotonicity is preserved through composition via
            // x -> 1 + x and x -> 1 - 1/x.
            // Finally we expand weight * (1 - 1 / (1 + freq * 1/norm)) to
            // weight - weight / (1 + freq * 1/norm), which runs slightly faster.
            return weight - weight / (1F + freq * normInverse);
        }

        public override float Score(float freq, long encodedNorm)
        {
            float normInverse = cache[((byte)encodedNorm) & 0xFF];
            return DoScore(freq, normInverse);
        }

        public override IBulkSimScorer AsBulkSimScorer()
        {
            return new AnonymousBulkSimScorer(this);
        }

        private sealed class AnonymousBulkSimScorer : IBulkSimScorer
        {
            private float[] normInverses = new float[0];
            public void Score(int size, float[] freqs, long[] norms, float[] scores)
            {
                if (this.normInverses.Length < size)
                {
                    this.normInverses = new float[ArrayUtil.Oversize(size, sizeof(float))];
                }

                float[] normInverses = this.normInverses;
                float[] cache = this.pclass.cache;
                for (int i = 0; i < size; ++i)
                {
                    normInverses[i] = cache[((byte)norms[i]) & 0xFF];
                }

                // Java's compiler vectorizes the loop over doScore.
                int upTo = 0;
                Vector<float> weights = new Vector<float>(this.pclass.weight);
                for (; upTo <= size - Vector<float>.Count; upTo += Vector<float>.Count)
                {
                    (weights - weights / (Vector<float>.One + new Vector<float>(freqs, upTo) * new Vector<float>(normInverses, upTo))).CopyTo(scores, upTo);
                }

                for (int i = upTo; i < size; ++i)
                {
                    scores[i] = this.pclass.DoScore(freqs[i], normInverses[i]);
                }
            }

            private readonly BM25Scorer pclass;
            public AnonymousBulkSimScorer(BM25Scorer pclass)
            {
                this.pclass = pclass;
            }
        }

        public override Explanation Explain(Explanation freq, long encodedNorm)
        {
            IList<Explanation> subs = new List<Explanation>(ExplainConstantFactors());
            Explanation tfExpl = ExplainTF(freq, encodedNorm);
            subs.Add(tfExpl);
            float normInverse = cache[((byte)encodedNorm) & 0xFF];
            // not using "product of" since the rewrite that we do in score()
            // introduces a small rounding error that CheckHits complains about
            return Explanation.Match(weight - weight / (1F + freq.Value.FloatValue * normInverse), "score(freq=" + freq.Value + "), computed as boost * idf * tf from:", subs);
        }

        private Explanation ExplainTF(Explanation freq, long norm)
        {
            IList<Explanation> subs = new List<Explanation>();
            subs.Add(freq);
            subs.Add(Explanation.Match(k1, "k1, term saturation parameter"));
            float doclen = LengthTable[((byte)norm) & 0xff];
            subs.Add(Explanation.Match(b, "b, length normalization parameter"));
            if ((norm & 0xFF) > 39)
            {
                subs.Add(Explanation.Match(doclen, "dl, length of field (approximate)"));
            }
            else
            {
                subs.Add(Explanation.Match(doclen, "dl, length of field"));
            }

            subs.Add(Explanation.Match(avgdl, "avgdl, average length of field"));
            float normInverse = 1F / (k1 * ((1 - b) + b * doclen / avgdl));
            return Explanation.Match(1F - 1F / (1 + freq.Value.FloatValue * normInverse), "tf, computed as freq / (freq + k1 * (1 - b + b * dl / avgdl)) from:", subs);
        }

        private IList<Explanation> ExplainConstantFactors()
        {
            IList<Explanation> subs = new List<Explanation>();
            // query boost
            if (boost != 1.0F)
            {
                subs.Add(Explanation.Match(boost, "boost"));
            }

            // idf
            subs.Add(idf);
            return subs;
        }
    }

    public override string ToString()
    {
        return "BM25(k1=" + JavaText.Format(k1) + ",b=" + JavaText.Format(b) + (k3 >= 0 ? ",k3=" + JavaText.Format(k3) : "") + ")";
    }

    /// <summary>
    /// Returns the <c>k1</c> parameter
    /// </summary>
    /// <seealso cref="BM25Similarity(float, float)"/>
    public float K1 => k1;

    /// <summary>
    /// Returns the <c>b</c> parameter
    /// </summary>
    /// <seealso cref="BM25Similarity(float, float)"/>
    public float B => b;

    /// <summary>
    /// Returns the <c>k3</c> parameter for query-side term frequency saturation. A negative
    /// value means saturation is disabled.
    /// </summary>
    public float K3 => k3;
}
