using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search.Similarities;
public abstract class Similarity
{
    /// <summary>
    /// True if overlap tokens (tokens with a position of increment of zero) are discounted from the
    /// document's length.
    /// </summary>
    private readonly bool discountOverlaps;
    /// <summary>
    /// Returns true if overlap tokens are discounted from the document's length.
    /// </summary>
    /// <remarks>@see#computeNorm</remarks>
    public bool GetDiscountOverlaps()
    {
        return discountOverlaps;
    }

    /// <summary>
    /// Default constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected Similarity() : this(true)
    {
    }

    /// <summary>
    /// Expert constructor that allows adjustment of {@link #getDiscountOverlaps()} at index-time.
    /// 
    /// <p>Overlap tokens are tokens such as synonyms, that have a {@link PositionIncrementAttribute}
    /// of zero from the analysis chain.
    /// 
    /// <p><b>NOTE</b>: If you modify this parameter, you'll need to re-index for it to take effect.
    /// </summary>
    /// <param name = "discountOverlaps">true if overlap tokens should not impact document length for scoring.</param>
    protected Similarity(bool discountOverlaps)
    {
        this.discountOverlaps = discountOverlaps;
    }

    /// <summary>
    /// Computes the normalization value for a field at index-time.
    /// 
    /// <p>The default implementation uses {@link SmallFloat#intToByte4} to encode the number of terms
    /// as a single byte.
    /// 
    /// <p><b>WARNING</b>: The default implementation is used by Lucene's supplied Similarity classes,
    /// which means you can change the Similarity at runtime without reindexing. If you override this
    /// method, you'll need to re-index documents for it to take effect.
    /// 
    /// <p>Matches in longer fields are less precise, so implementations of this method usually set
    /// smaller values when <code>state.getLength()</code> is large, and larger values when <code>
    /// state.getLength()</code> is small.
    /// 
    /// <p>Note that for a given term-document frequency, greater unsigned norms must produce scores
    /// that are lower or equal, ie. for two encoded norms {@code n1} and {@code n2} so that {@code
    /// Long.compareUnsigned(n1, n2) > 0} then {@code SimScorer.score(freq, n1) <  =  ///SimScorer.score ( freq , n2 ) } for  any  legal { @ code  freq } . 
    /// 
    /// <p>{@code 0} is not a legal norm, so {@code 1} is the norm that produces the highest scores.
    /// </summary>
    /// <param name = "state">accumulated state of term processing for this field</param>
    /// <returns>computed norm value</returns>
    /// <remarks>@lucene.experimental</remarks>
    public virtual long ComputeNorm(FieldInvertState state)
    {
        int numTerms;
        if (state.GetIndexOptions() == IndexOptions.DOCS)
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
    /// Compute any collection-level weight (e.g. IDF, average document length, etc) needed for scoring
    /// a query.
    /// </summary>
    /// <param name = "boost">a multiplicative factor to apply to the produces scores</param>
    /// <param name = "collectionStats">collection-level statistics, such as the number of tokens in the
    ///     collection.</param>
    /// <param name = "termStats">term-level statistics, such as the document frequency of a term across the
    ///     collection.</param>
    /// <returns>SimWeight object with the information this Similarity needs to score a query.</returns>
    public abstract Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats);
    /// <summary>
    /// Stores the weight for a query across the indexed collection. This abstract implementation is
    /// empty; descendants of {@code Similarity} should subclass {@code SimWeight} and define the
    /// statistics they require in the subclass. Examples include idf, average field length, etc.
    /// </summary>
    public abstract class SimScorer
    {
        /// <summary>
        /// Sole constructor. (For invocation by subclass constructors.)
        /// </summary>
        protected SimScorer()
        {
        }

        /// <summary>
        /// Score a single document. {@code freq} is the document-term sloppy frequency and must be
        /// finite and positive. {@code norm} is the encoded normalization factor as computed by {@link
        /// Similarity#computeNorm(FieldInvertState)} at index time, or {@code 1} if norms are disabled.
        /// {@code norm} is never {@code 0}.
        /// 
        /// <p>Score must not decrease when {@code freq} increases, ie. if {@code freq1 > freq2}, then
        /// {@code score(freq1, norm) >= score(freq2, norm)} for any value of {@code norm} that may be
        /// produced by {@link Similarity#computeNorm(FieldInvertState)}.
        /// 
        /// <p>Score must not increase when the unsigned {@code norm} increases, ie. if {@code
        /// Long.compareUnsigned(norm1, norm2) > 0} then {@code score(freq, norm1) <  =  score ( freq , norm2 ) } ///for  any  legal { @ code  freq } . 
        /// 
        /// <p>As a consequence, the maximum score that this scorer can produce is bound by {@code
        /// score(float.MaxValue, 1)}.
        /// </summary>
        /// <param name = "freq">sloppy term frequency, must be finite and positive</param>
        /// <param name = "norm">encoded normalization factor or {@code 1} if norms are disabled</param>
        /// <returns>document's score</returns>
        public abstract float Score(float freq, long norm);
        /// <summary>
        /// Explain the score for a single document
        /// </summary>
        /// <param name = "freq">Explanation of how the sloppy term frequency was computed</param>
        /// <param name = "norm">encoded normalization factor, as returned by {@link Similarity#computeNorm}, or
        ///     {@code 1} if norms are disabled</param>
        /// <returns>document's score</returns>
        public virtual Explanation Explain(Explanation freq, long norm)
        {
            return Explanation.Match(Score(freq.GetValue().FloatValue(), norm), "score(freq=" + freq.GetValue() + "), with freq of:", Collections.Singleton(freq));
        }
    }
}