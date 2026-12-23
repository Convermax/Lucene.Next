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
public abstract class SimilarityBase : Similarity
{
    /// <summary>
    /// For {@link #log2(double)}. Precomputed for efficiency reasons.
    /// </summary>
    private static readonly double LOG_2 = Math.Log(2);
    /// <summary>
    /// Default constructor: parameter-free
    /// </summary>
    public SimilarityBase() : base()
    {
    }

    /// <summary>
    /// Primary constructor.
    /// </summary>
    public SimilarityBase(bool discountOverlaps) : base(discountOverlaps)
    {
    }

    public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        Lucene.Search.Similarities.Similarity.SimScorer[] weights = new Lucene.Search.Similarities.Similarity.SimScorer[termStats.Length];
        for (int i = 0; i < termStats.Length; i++)
        {
            BasicStats stats = NewStats(fieldStats.field, boost);
            FillBasicStats(stats, fieldStats, termStats[i]);
            weights[i] = new BasicSimScorer(stats, this);
        }

        if (weights.Length == 1)
        {
            return weights[0];
        }
        else
        {
            return new MultiSimilarity.MultiSimScorer(weights);
        }
    }

    /// <summary>
    /// Factory method to return a custom stats object
    /// </summary>
    protected virtual BasicStats NewStats(string field, double boost)
    {
        return new BasicStats(field, boost);
    }

    /// <summary>
    /// Fills all member fields defined in {@code BasicStats} in {@code stats}. Subclasses can override
    /// this method to fill additional stats.
    /// </summary>
    protected virtual void FillBasicStats(BasicStats stats, FieldStats fieldStats, TermStats termStats)
    {
        // TODO: validate this for real, somewhere else
        if (Asserts.Enabled && !(termStats.totalTermFreq <= fieldStats.sumTotalTermFreq))
            throw new InvalidOperationException("termStats.TotalTermFreq()<=fieldStats.SumTotalTermFreq()");
        if (Asserts.Enabled && !(termStats.docFreq <= fieldStats.sumDocFreq))
            throw new InvalidOperationException("termStats.DocFreq()<=fieldStats.SumDocFreq()");
        // TODO: add sumDocFreq for field (numberOfFieldPostings)
        stats.SetNumberOfDocuments(fieldStats.docCount);
        stats.SetNumberOfFieldTokens(fieldStats.sumTotalTermFreq);
        stats.SetAvgFieldLength(fieldStats.sumTotalTermFreq / (double)(fieldStats.docCount));
        stats.SetDocFreq(termStats.docFreq);
        stats.SetTotalTermFreq(termStats.totalTermFreq);
    }

    /// <summary>
    /// Scores the document {@code doc}.
    /// 
    /// <p>Subclasses must apply their scoring formula in this class.
    /// </summary>
    /// <param name = "stats">the corpus level statistics.</param>
    /// <param name = "freq">the term frequency.</param>
    /// <param name = "docLen">the document length.</param>
    /// <returns>the score.</returns>
    protected internal abstract double Score(BasicStats stats, double freq, double docLen);
    internal double TestScore(BasicStats stats, double freq, double docLen)
    {
        return Score(stats, freq, docLen);
    }
    /// <summary>
    /// Subclasses should implement this method to explain the score. {@code expl} already contains the
    /// score, the name of the class and the doc id, as well as the term frequency and its explanation;
    /// subclasses can add additional clauses to explain details of their scoring formulae.
    /// 
    /// <p>The default implementation does nothing.
    /// </summary>
    /// <param name = "subExpls">the list of details of the explanation to extend</param>
    /// <param name = "stats">the corpus level statistics.</param>
    /// <param name = "freq">the term frequency.</param>
    /// <param name = "docLen">the document length.</param>
    protected virtual void Explain(IList<Explanation> subExpls, BasicStats stats, double freq, double docLen)
    {
    }

    /// <summary>
    /// Explains the score. The implementation here provides a basic explanation in the format
    /// <em>score(name-of-similarity, doc=doc-id, freq=term-frequency), computed from:</em>, and
    /// attaches the score (computed via the {@link #score(BasicStats, double, double)} method) and the
    /// explanation for the term frequency. Subclasses content with this format may add additional
    /// details in {@link #explain(List, BasicStats, double, double)}.
    /// </summary>
    /// <param name = "stats">the corpus level statistics.</param>
    /// <param name = "freq">the term frequency and its explanation.</param>
    /// <param name = "docLen">the document length.</param>
    /// <returns>the explanation.</returns>
    protected internal virtual Explanation Explain(BasicStats stats, Explanation freq, double docLen)
    {
        IList<Explanation> subs = new List<Explanation>();
        Explain(subs, stats, freq.GetValue().FloatValue(), docLen);
        return Explanation.Match((float)(Score(stats, freq.GetValue().FloatValue(), docLen)), "score(" + GetType().GetSimpleName() + ", freq=" + freq.GetValue() + "), computed from:", subs);
    }

    internal Explanation TestExplain(BasicStats stats, Explanation freq, double docLen)
    {
        return Explain(stats, freq, docLen);   
    }

    /// <summary>
    /// Subclasses must override this method to return the name of the Similarity and preferably the
    /// values of parameters (if any) as well.
    /// </summary>
    public abstract override string ToString();
    // ------------------------------ Norm handling ------------------------------
    /// <summary>
    /// Cache of decoded bytes.
    /// </summary>
    private static readonly float[] LENGTH_TABLE = new float[256];
    static SimilarityBase()
    {
        for (int i = 0; i < 256; i++)
        {
            LENGTH_TABLE[i] = SmallFloat.Byte4ToInt((byte)(i));
        }
    }

    // ----------------------------- Static methods ------------------------------
    /// <summary>
    /// Returns the base two logarithm of {@code x}.
    /// </summary>
    public static double Log2(double x)
    {
        // Put this to a 'util' class if we need more of these.
        return Math.Log(x) / LOG_2;
    }

    // --------------------------------- Classes ---------------------------------
    /// <summary>
    /// Delegates the {@link #score(float, long)} and {@link #explain(Explanation, long)} methods to
    /// {@link SimilarityBase#score(BasicStats, double, double)} and {@link
    /// SimilarityBase#explain(BasicStats, Explanation, double)}, respectively.
    /// </summary>
    internal sealed class BasicSimScorer : Lucene.Search.Similarities.Similarity.SimScorer
    {
        internal readonly BasicStats stats;
        private readonly SimilarityBase pclass;

        internal BasicSimScorer(BasicStats stats, SimilarityBase pclass)
        {
            this.pclass = pclass;
            this.stats = stats;
        }

        internal double GetLengthValue(long norm)
        {
            return LENGTH_TABLE[(uint)((byte)(norm))];
        }

        public override float Score(float freq, long norm)
        {
            return (float)(this.pclass.Score(stats, freq, GetLengthValue(norm)));
        }

        public override Explanation Explain(Explanation freq, long norm)
        {
            return this.pclass.Explain(stats, freq, GetLengthValue(norm));
        }
    }
}