using Lucene.Search;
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
public abstract class TFIDFSimilarity : Similarity
{
    /// <summary>
    /// Default constructor: parameter-free
    /// </summary>
    public TFIDFSimilarity() : base()
    {
    }

    /// <summary>
    /// Primary constructor.
    /// </summary>
    public TFIDFSimilarity(bool discountOverlaps) : base(discountOverlaps)
    {
    }

    /// <summary>
    /// Computes a score factor based on a term or phrase's frequency in a document. This value is
    /// multiplied by the {@link #idf(long, long)} factor for each term in the query and these products
    /// are then summed to form the initial score for a document.
    /// 
    /// <p>Terms and phrases repeated in a document indicate the topic of the document, so
    /// implementations of this method usually return larger values when <code>freq</code> is large,
    /// and smaller values when <code>freq</code> is small.
    /// </summary>
    /// <param name = "freq">the frequency of a term within a document</param>
    /// <returns>a score factor based on a term's within-document frequency</returns>
    public abstract float Tf(float freq);
    /// <summary>
    /// Computes a score factor for a simple term and returns an explanation for that score factor.
    /// 
    /// <p>The default implementation uses:
    /// 
    /// <pre><code class="language-java">
    /// idf(docFreq, docCount);
    /// </code></pre>
    /// 
    /// Note that {@link FieldStats#docCount()} is used instead of {@link
    /// Lucene.index.IndexReader#numDocs() IndexReader#numDocs()} because also {@link
    /// TermStats#docFreq()} is used, and when the latter is inaccurate, so is {@link
    /// FieldStats#docCount()}, and in the same direction. In addition, {@link FieldStats#docCount()}
    /// does not skew when fields are sparse.
    /// </summary>
    /// <param name = "fieldStats">collection-level statistics</param>
    /// <param name = "termStats">term-level statistics for the term</param>
    /// <returns>an {@link Explanation} that includes both an idf score factor and an explanation for
    /// the     term.</returns>
    public virtual Explanation IdfExplain(FieldStats fieldStats, TermStats termStats)
    {
        long df = termStats.docFreq;
        long docCount = fieldStats.docCount;
        float idf = Idf(df, docCount);
        return Explanation.Match(idf, "idf(docFreq, docCount)", Explanation.Match(df, "docFreq, number of documents containing term"), Explanation.Match(docCount, "docCount, total number of documents with field"));
    }

    /// <summary>
    /// Computes a score factor for a phrase.
    /// 
    /// <p>The default implementation sums the idf factor for each term in the phrase.
    /// </summary>
    /// <param name = "fieldStats">collection-level statistics</param>
    /// <param name = "termStats">term-level statistics for the terms in the phrase</param>
    /// <returns>an {@link Explanation} that includes both an idf score factor for the phrase and an
    ///     explanation for each term.</returns>
    public virtual Explanation IdfExplain(FieldStats fieldStats, TermStats[] termStats)
    {
        // sum into a double before casting into a float
        double idf = 0D;
        IList<Explanation> subs = new List<Explanation>();
        foreach (TermStats stat in termStats)
        {
            Explanation idfExplain = IdfExplain(fieldStats, stat);
            subs.Add(idfExplain);
            idf += idfExplain.GetValue().FloatValue();
        }

        return Explanation.Match((float)(idf), "idf(), sum of:", subs);
    }

    /// <summary>
    /// Computes a score factor based on a term's document frequency (the number of documents which
    /// contain the term). This value is multiplied by the {@link #tf(float)} factor for each term in
    /// the query and these products are then summed to form the initial score for a document.
    /// 
    /// <p>Terms that occur in fewer documents are better indicators of topic, so implementations of
    /// this method usually return larger values for rare terms, and smaller values for common terms.
    /// </summary>
    /// <param name = "docFreq">the number of documents which contain the term</param>
    /// <param name = "docCount">the total number of documents in the collection</param>
    /// <returns>a score factor based on the term's document frequency</returns>
    public abstract float Idf(long docFreq, long docCount);
    /// <summary>
    /// Compute an index-time normalization value for this field instance.
    /// </summary>
    /// <param name = "length">the number of terms in the field, optionally {@link #getDiscountOverlaps()
    ///     discounting overlaps}</param>
    /// <returns>a length normalization value</returns>
    public abstract float LengthNorm(int length);
    /// <summary>
    /// Cache of decoded bytes.
    /// </summary>
    private static readonly int[] LENGTH_TABLE = new int[256];
    static TFIDFSimilarity()
    {
        for (int i = 0; i < 256; i++)
        {
            LENGTH_TABLE[i] = SmallFloat.Byte4ToInt((byte)(i));
        }
    }

    public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        Explanation idf = termStats.Length == 1 ? IdfExplain(fieldStats, termStats[0]) : IdfExplain(fieldStats, termStats);
        float[] normTable = new float[256];
        for (int i = 1; i < 256; ++i)
        {
            float norm = LengthNorm(LENGTH_TABLE[i]);
            normTable[i] = norm;
        }

        normTable[0] = 1F / normTable[255];
        return new TFIDFScorer(this, boost, idf, normTable);
    }

    /// <summary>
    /// Field statistics for the TF-IDF model. The only statistic of interest to this model is idf.
    /// </summary>
    internal class TFIDFScorer : Lucene.Search.Similarities.Similarity.SimScorer
    {
        /// <summary>
        /// The idf and its explanation
        /// </summary>
        private readonly Explanation idf;
        private readonly float boost;
        private readonly float queryWeight;
        internal readonly float[] normTable;
        public TFIDFScorer(TFIDFSimilarity pclass, float boost, Explanation idf, float[] normTable)
        {
            this.pclass = pclass;
            // TODO: Validate?
            this.idf = idf;
            this.boost = boost;
            this.queryWeight = boost * idf.GetValue().FloatValue();
            this.normTable = normTable;
        }

        public override float Score(float freq, long norm)
        {
            // compute tf(f)*weight
            float raw = this.pclass.Tf(freq) * queryWeight;
            float normValue = normTable[(int)((norm & 0xFF))];
            // normalize for field
            return raw * normValue;
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            return ExplainScore(freq, norm, normTable);
        }

        private Explanation ExplainScore(Explanation freq, long encodedNorm, float[] normTable)
        {
            IList<Explanation> subs = new List<Explanation>();
            if (boost != 1F)
            {
                subs.Add(Explanation.Match(boost, "boost"));
            }

            subs.Add(idf);
            Explanation tf = Explanation.Match(this.pclass.Tf(freq.GetValue().FloatValue()), "tf(freq=" + freq.GetValue() + "), with freq of:", freq);
            subs.Add(tf);
            float norm = normTable[(int)((encodedNorm & 0xFF))];
            Explanation fieldNorm = Explanation.Match(norm, "fieldNorm");
            subs.Add(fieldNorm);
            return Explanation.Match(queryWeight * tf.GetValue().FloatValue() * norm, "score(freq=" + freq.GetValue() + "), product of:", subs);
        }

        private readonly TFIDFSimilarity pclass;
    }
}