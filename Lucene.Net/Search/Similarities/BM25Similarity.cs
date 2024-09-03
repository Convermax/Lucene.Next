using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search.Similarities;
public class BM25Similarity : Similarity
{
    private readonly float k1;
    private readonly float b;
    private readonly bool discountOverlaps;
    /// <summary>
    /// BM25 with the supplied parameter values.
    /// </summary>
    /// <param name = "k1">Controls non-linear term frequency normalization (saturation).</param>
    /// <param name = "b">Controls to what degree document length normalizes tf values.</param>
    /// <param name = "discountOverlaps">True if overlap tokens (tokens with a position of increment of zero)
    ///     are discounted from the document's length.</param>
    /// <exception cref = "IllegalArgumentException">if {@code k1} is infinite or negative, or if {@code b} is not
    ///     within the range {@code [0..1]}</exception>
    public BM25Similarity(float k1, float b, bool discountOverlaps)
    {
        if (Float.IsFinite(k1) == false || k1 < 0)
        {
            throw new ArgumentException("illegal k1 value: " + k1 + ", must be a non-negative finite value");
        }

        if (Float.IsNaN(b) || b < 0 || b > 1)
        {
            throw new ArgumentException("illegal b value: " + b + ", must be between 0 and 1");
        }

        this.k1 = k1;
        this.b = b;
        this.discountOverlaps = discountOverlaps;
    }

    /// <summary>
    /// BM25 with the supplied parameter values.
    /// </summary>
    /// <param name = "k1">Controls non-linear term frequency normalization (saturation).</param>
    /// <param name = "b">Controls to what degree document length normalizes tf values.</param>
    /// <exception cref = "IllegalArgumentException">if {@code k1} is infinite or negative, or if {@code b} is not
    ///     within the range {@code [0..1]}</exception>
    public BM25Similarity(float k1, float b) : this(k1, b, true)
    {
    }

    /// <summary>
    /// BM25 with these default values:
    /// 
    /// <ul>
    ///   <li>{@code k1 = 1.2}
    ///   <li>{@code b = 0.75}
    /// </ul>
    /// 
    /// and the supplied parameter value:
    /// </summary>
    /// <param name = "discountOverlaps">True if overlap tokens (tokens with a position of increment of zero)
    ///     are discounted from the document's length.</param>
    public BM25Similarity(bool discountOverlaps) : this(1.2F, 0.75F, discountOverlaps)
    {
    }

    /// <summary>
    /// BM25 with these default values:
    /// 
    /// <ul>
    ///   <li>{@code k1 = 1.2}
    ///   <li>{@code b = 0.75}
    ///   <li>{@code discountOverlaps = true}
    /// </ul>
    /// </summary>
    public BM25Similarity() : this(1.2F, 0.75F, true)
    {
    }

    /// <summary>
    /// Implemented as <code>log(1 + (docCount - docFreq + 0.5)/(docFreq + 0.5))</code>.
    /// </summary>
    protected virtual float Idf(long docFreq, long docCount)
    {
        return (float)(Math.Log(1 + (docCount - docFreq + 0.5) / (docFreq + 0.5)));
    }

    /// <summary>
    /// The default implementation computes the average as <code>sumTotalTermFreq / docCount</code>
    /// </summary>
    protected virtual float AvgFieldLength(CollectionStatistics collectionStats)
    {
        return (float)((collectionStats.SumTotalTermFreq() / (double)(collectionStats.DocCount())));
    }

    /// <summary>
    /// Returns true if overlap tokens are discounted from the document's length.
    /// </summary>
    /// <remarks>@see#BM25Similarity(float, float, boolean)</remarks>
    public virtual bool GetDiscountOverlaps()
    {
        return discountOverlaps;
    }

    /// <summary>
    /// Cache of decoded bytes.
    /// </summary>
    private static readonly float[] LENGTH_TABLE = new float[256];
    static BM25Similarity()
    {
        for (int i = 0; i < 256; i++)
        {
            LENGTH_TABLE[i] = SmallFloat.Byte4ToInt((byte)(i));
        }
    }

    public override long ComputeNorm(FieldInvertState state)
    {
        int numTerms;
        if (state.GetIndexOptions() == IndexOptions.DOCS && state.GetIndexCreatedVersionMajor() >= 8)
        {
            numTerms = state.GetUniqueTermCount();
        }
        else if (discountOverlaps)
        {
            numTerms = state.GetLength() - state.GetNumOverlap();
        }
        else
        {
            numTerms = state.GetLength();
        }

        return SmallFloat.IntToByte4(numTerms);
    }

    /// <summary>
    /// Computes a score factor for a simple term and returns an explanation for that score factor.
    /// 
    /// <p>The default implementation uses:
    /// 
    /// <pre class="prettyprint">
    /// idf(docFreq, docCount);
    /// </pre>
    /// 
    /// Note that {@link CollectionStatistics#docCount()} is used instead of {@link
    /// org.apache.lucene.index.IndexReader#numDocs() IndexReader#numDocs()} because also {@link
    /// TermStatistics#docFreq()} is used, and when the latter is inaccurate, so is {@link
    /// CollectionStatistics#docCount()}, and in the same direction. In addition, {@link
    /// CollectionStatistics#docCount()} does not skew when fields are sparse.
    /// </summary>
    /// <param name = "collectionStats">collection-level statistics</param>
    /// <param name = "termStats">term-level statistics for the term</param>
    /// <returns>an Explain object that includes both an idf score factor and an explanation for the
    ///     term.</returns>
    public virtual Explanation IdfExplain(CollectionStatistics collectionStats, TermStatistics termStats)
    {
        long df = termStats.DocFreq();
        long docCount = collectionStats.DocCount();
        float idf = Idf(df, docCount);
        return Explanation.Match(idf, "idf, computed as log(1 + (N - n + 0.5) / (n + 0.5)) from:", Explanation.Match(df, "n, number of documents containing term"), Explanation.Match(docCount, "N, total number of documents with field"));
    }

    /// <summary>
    /// Computes a score factor for a phrase.
    /// 
    /// <p>The default implementation sums the idf factor for each term in the phrase.
    /// </summary>
    /// <param name = "collectionStats">collection-level statistics</param>
    /// <param name = "termStats">term-level statistics for the terms in the phrase</param>
    /// <returns>an Explain object that includes both an idf score factor for the phrase and an
    ///     explanation for each term.</returns>
    public virtual Explanation IdfExplain(CollectionStatistics collectionStats, TermStatistics[] termStats)
    {
        // sum into a double before casting into a float
        double idf = 0;
        IList<Explanation> details = new List();
        foreach (TermStatistics stat in termStats)
        {
            Explanation idfExplain = IdfExplain(collectionStats, stat);
            details.Add(idfExplain);
            idf += idfExplain.GetValue().FloatValue();
        }

        return Explanation.Match((float)(idf), "idf, sum of:", details);
    }

    public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
    {
        Explanation idf = termStats.Length == 1 ? IdfExplain(collectionStats, termStats[0]) : IdfExplain(collectionStats, termStats);
        float avgdl = AvgFieldLength(collectionStats);
        float[] cache = new float[256];
        for (int i = 0; i < cache.Length; i++)
        {
            cache[i] = 1F / (k1 * ((1 - b) + b * LENGTH_TABLE[i] / avgdl));
        }

        return new BM25Scorer(boost, k1, b, idf, avgdl, cache);
    }

    /// <summary>
    /// Collection statistics for the BM25 model.
    /// </summary>
    private class BM25Scorer : Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer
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
            this.weight = boost * idf.GetValue().FloatValue();
        }

        public override float Score(float freq, long encodedNorm)
        {
            // weight - weight / (1 + freq * 1/norm), which runs slightly faster.
            float normInverse = cache[((byte)(encodedNorm)) & 0xFF];
            return weight - weight / (1F + freq * normInverse);
        }

        public override Explanation Explain(Explanation freq, long encodedNorm)
        {
            IList<Explanation> subs = new List(ExplainConstantFactors());
            Explanation tfExpl = ExplainTF(freq, encodedNorm);
            subs.Add(tfExpl);
            float normInverse = cache[((byte)(encodedNorm)) & 0xFF];
            // introduces a small rounding error that CheckHits complains about
            return Explanation.Match(weight - weight / (1F + freq.GetValue().FloatValue() * normInverse), "score(freq=" + freq.GetValue() + "), computed as boost * idf * tf from:", subs);
        }

        private Explanation ExplainTF(Explanation freq, long norm)
        {
            IList<Explanation> subs = new List();
            subs.Add(freq);
            subs.Add(Explanation.Match(k1, "k1, term saturation parameter"));
            float doclen = LENGTH_TABLE[((byte)(norm)) & 0xff];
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
            return Explanation.Match(1F - 1F / (1 + freq.GetValue().FloatValue() * normInverse), "tf, computed as freq / (freq + k1 * (1 - b + b * dl / avgdl)) from:", subs);
        }

        private IList<Explanation> ExplainConstantFactors()
        {
            IList<Explanation> subs = new List();
            // query boost
            if (boost != 1F)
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
        return "BM25(k1=" + k1 + ",b=" + b + ")";
    }

    /// <summary>
    /// Returns the <code>k1</code> parameter
    /// </summary>
    /// <remarks>@see#BM25Similarity(float, float)</remarks>
    public float GetK1()
    {
        return k1;
    }

    /// <summary>
    /// Returns the <code>b</code> parameter
    /// </summary>
    /// <remarks>@see#BM25Similarity(float, float)</remarks>
    public float GetB()
    {
        return b;
    }
}