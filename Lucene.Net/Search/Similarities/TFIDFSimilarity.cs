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
public abstract class TFIDFSimilarity : Similarity
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    public TFIDFSimilarity()
    {
    }

    /// <summary>
    /// True if overlap tokens (tokens with a position of increment of zero) are discounted from the
    /// document's length.
    /// </summary>
    protected bool discountOverlaps = true;
    /// <summary>
    /// Determines whether overlap tokens (Tokens with 0 position increment) are ignored when computing
    /// norm. By default this is true, meaning overlap tokens do not count when computing norms.
    /// </summary>
    /// <remarks>
    /// @lucene.experimental
    /// @see#computeNorm
    /// </remarks>
    public virtual void SetDiscountOverlaps(bool v)
    {
        discountOverlaps = v;
    }

    /// <summary>
    /// Returns true if overlap tokens are discounted from the document's length.
    /// </summary>
    /// <remarks>@see#setDiscountOverlaps</remarks>
    public virtual bool GetDiscountOverlaps()
    {
        return discountOverlaps;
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
        return Explanation.Match(idf, "idf(docFreq, docCount)", Explanation.Match(df, "docFreq, number of documents containing term"), Explanation.Match(docCount, "docCount, total number of documents with field"));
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
        IList<Explanation> subs = new List();
        foreach (TermStatistics stat in termStats)
        {
            Explanation idfExplain = IdfExplain(collectionStats, stat);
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
    /// <param name = "length">the number of terms in the field, optionally {@link #setDiscountOverlaps(boolean)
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

    public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
    {
        Explanation idf = termStats.Length == 1 ? IdfExplain(collectionStats, termStats[0]) : IdfExplain(collectionStats, termStats);
        float[] normTable = new float[256];
        for (int i = 1; i < 256; ++i)
        {
            float norm = LengthNorm(LENGTH_TABLE[i]);
            normTable[i] = norm;
        }

        normTable[0] = 1F / normTable[255];
        return new TFIDFScorer(boost, idf, normTable);
    }

    /// <summary>
    /// Collection statistics for the TF-IDF model. The only statistic of interest to this model is
    /// idf.
    /// </summary>
    internal class TFIDFScorer : Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer
    {
        /// <summary>
        /// The idf and its explanation
        /// </summary>
        private readonly Explanation idf;
        private readonly float boost;
        private readonly float queryWeight;
        internal readonly float[] normTable;
        public TFIDFScorer(float boost, Explanation idf, float[] normTable)
        {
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
            Explanation tf = Explanation.Match(Tf(freq.GetValue().FloatValue()), "tf(freq=" + freq.GetValue() + "), with freq of:", freq);
            subs.Add(tf);
            float norm = normTable[(int)((encodedNorm & 0xFF))];
            Explanation fieldNorm = Explanation.Match(norm, "fieldNorm");
            subs.Add(fieldNorm);
            return Explanation.Match(queryWeight * tf.GetValue().FloatValue() * norm, "score(freq=" + freq.GetValue() + "), product of:", subs);
        }

        private readonly TFIDFSimilarity pclass;
    }
}