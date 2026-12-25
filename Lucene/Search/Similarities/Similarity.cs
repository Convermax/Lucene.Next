using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Similarity defines the components of Lucene scoring.
/// </para>
/// <para>
/// Expert: Scoring API.
/// </para>
/// <para>
/// This is a low-level API, you should only extend this API if you want to implement an
/// information retrieval <i>model</i>. If you are instead looking for a convenient way to alter
/// Lucene's scoring, consider just tweaking the default implementation: <see cref="BM25Similarity"/> or
/// extend <see cref="SimilarityBase"/>, which makes it easy to compute a score from index statistics.
/// </para>
/// <para>
/// Similarity determines how Lucene weights terms, and Lucene interacts with this class at both
/// index-time and query-time.
/// </para>
/// <para>
/// &lt;a id="indextime"&gt;Indexing Time&lt;/a&gt; At indexing time, the indexer calls <c>ComputeNorm(FieldInvertState)</c>, allowing the Similarity implementation to set a per-document
/// value for the field that will be later accessible via <c>Lucene.Index.LeafReader.GetNormValues(string)</c>. Lucene makes no assumption about what
/// is in this norm, but it is most useful for encoding length normalization information.
/// </para>
/// <para>
/// Implementations should carefully consider how the normalization is encoded: while Lucene's
/// default implementation encodes length normalization information with <see cref="SmallFloat"/> into a
/// single byte, this might not be suitable for all purposes.
/// </para>
/// <para>
/// Many formulas require the use of average document length, which can be computed via a
/// combination of <c>FieldStats.SumTotalTermFreq()</c> and <c>FieldStats.DocCount()</c>.
/// </para>
/// <para>
/// Additional scoring factors can be stored in named <see cref="Lucene.Documents.NumericDocValuesField"/>s and accessed
/// at query-time with <c>Lucene.Index.LeafReader.GetNumericDocValues(string)</c>.
/// However this should not be done in the <see cref="Similarity"/> but externally, for instance by using
/// <c>FunctionScoreQuery</c>.
/// </para>
/// <para>
/// Finally, using index-time boosts (either via folding into the normalization byte or via
/// DocValues), is an inefficient way to boost the scores of different fields if the boost will be
/// the same for every document, instead the Similarity can simply take a constant boost parameter
/// <i>C</i>, and <see cref="PerFieldSimilarityWrapper"/> can return different instances with different
/// boosts depending upon field name.
/// </para>
/// <para>
/// &lt;a id="querytime"&gt;Query time&lt;/a&gt; At query-time, Queries interact with the Similarity via these
/// steps:
/// </para>
/// <list type="number">
/// <item><description>The <c>Scorer(float, FieldStats, TermStats[])</c> method is called a single time,
///       allowing the implementation to compute any statistics (such as IDF, average document
///       length, etc) across <i>the entire field</i>. The <c>TermStats</c> and <see cref="Lucene.Search.FieldStats"/>
///       passed in already contain all of the raw statistics involved, so a Similarity can freely
///       use any combination of statistics without causing any additional I/O. Lucene makes no
///       assumption about what is stored in the returned <see cref="Lucene.Search.Similarities.Similarity.SimScorer"/> object.</description></item>
/// <item><description>Then <see cref="Lucene.Search.Similarities.Similarity.SimScorer.Score(float, long)"/> is called for every matching document to compute
///       its score.</description></item>
/// </list>
/// <para>
/// &lt;a id="explaintime"&gt;Explanations&lt;/a&gt; When <see cref="Lucene.Search.IndexSearcher.Explain(Query, int)"/> is called, queries consult the
/// Similarity's DocScorer for an explanation of how it computed its score. The query passes in a the
/// document id and an explanation of how the frequency was computed.
/// </para>
/// </summary>
/// <remarks>
/// <para>See <c>Lucene.Index.IndexWriterConfig.SetSimilarity(Similarity)</c></para>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// </remarks>
/// <seealso cref="Lucene.Search.IndexSearcher.SetSimilarity(Similarity)"/>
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
    /// <seealso cref="ComputeNorm"/>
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
    /// <para>
    /// Expert constructor that allows adjustment of <see cref="GetDiscountOverlaps()"/> at index-time.
    /// </para>
    /// <para>
    /// Overlap tokens are tokens such as synonyms, that have a <see cref="Lucene.Analysis.TokenAttributes.IPositionIncrementAttribute"/>
    /// of zero from the analysis chain.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: If you modify this parameter, you'll need to re-index for it to take effect.
    /// </para>
    /// </summary>
    /// <param name="discountOverlaps">true if overlap tokens should not impact document length for scoring.</param>
    protected Similarity(bool discountOverlaps)
    {
        this.discountOverlaps = discountOverlaps;
    }

    /// <summary>
    /// <para>
    /// Computes the normalization value for a field at index-time.
    /// </para>
    /// <para>
    /// The default implementation uses <c>SmallFloat.IntToByte4</c> to encode the number of terms
    /// as a single byte.
    /// </para>
    /// <para>
    /// <b>WARNING</b>: The default implementation is used by Lucene's supplied Similarity classes,
    /// which means you can change the Similarity at runtime without reindexing. If you override this
    /// method, you'll need to re-index documents for it to take effect.
    /// </para>
    /// <para>
    /// Matches in longer fields are less precise, so implementations of this method usually set
    /// smaller values when <c>state.getLength()</c> is large, and larger values when <c>state.getLength()</c> is small.
    /// </para>
    /// <para>
    /// Note that for a given term-document frequency, greater unsigned norms must produce scores
    /// that are lower or equal, ie. for two encoded norms <c>n1</c> and <c>n2</c> so that <c>Long.compareUnsigned(n1, n2) &gt; 0</c> then <c>SimScorer.score(freq, n1) &lt;= SimScorer.score(freq, n2)</c> for any legal <c>freq</c>.
    /// </para>
    /// <para>
    /// <c>0</c> is not a legal norm, so <c>1</c> is the norm that produces the highest scores.
    /// </para>
    /// </summary>
    /// <param name="state">accumulated state of term processing for this field</param>
    /// <returns>computed norm value</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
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
    /// <para>
    /// Computes the weight for a query term based on how many times it appears in the query. This is
    /// used during query rewriting to compute the boost for duplicate query terms.
    /// </para>
    /// <para>
    /// The default implementation returns <c>queryTermFrequency</c> as a float, which preserves
    /// the existing linear boost behavior. Subclasses may override this to apply saturation (e.g.
    /// BM25's k3 parameter).
    /// </para>
    /// </summary>
    /// <param name="queryTermFrequency">the number of times a term appears in the query</param>
    /// <returns>the computed weight for this query term frequency</returns>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    public virtual float ComputeQueryTermWeight(int queryTermFrequency)
    {
        return (float)queryTermFrequency;
    }

    /// <summary>
    /// Compute any field-level weight (e.g. IDF, average document length, etc) needed for scoring a
    /// query.
    /// </summary>
    /// <param name = "boost">a multiplicative factor to apply to the produces scores</param>
    /// <param name = "fieldStats">field-level statistics, such as the number of tokens in the field.</param>
    /// <param name = "termStats">term-level statistics, such as the document frequency of a term across the
    ///     field.</param>
    /// <returns>SimWeight object with the information this Similarity needs to score a query.</returns>
    public abstract Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats);
    /// <summary>
    /// Stores the weight for a query across the indexed field. This abstract implementation is empty;
    /// descendants of <c>Similarity</c> should subclass <c>SimWeight</c> and define the statistics
    /// they require in the subclass. Examples include idf, average field length, etc.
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
        /// <para>
        /// Score a single document. <c>freq</c> is the document-term sloppy frequency and must be
        /// finite and positive. <c>norm</c> is the encoded normalization factor as computed by <see cref="Similarity.ComputeNorm(FieldInvertState)"/> at index time, or <c>1</c> if norms are disabled.
        /// <c>norm</c> is never <c>0</c>.
        /// </para>
        /// <para>
        /// Score must not decrease when <c>freq</c> increases, ie. if <c>freq1 &gt; freq2</c>, then
        /// <c>score(freq1, norm) &gt;= score(freq2, norm)</c> for any value of <c>norm</c> that may be
        /// produced by <see cref="Similarity.ComputeNorm(FieldInvertState)"/>.
        /// </para>
        /// <para>
        /// Score must not increase when the unsigned <c>norm</c> increases, ie. if <c>Long.compareUnsigned(norm1, norm2) &gt; 0</c> then <c>score(freq, norm1) &lt;= score(freq, norm2)</c>
        /// for any legal <c>freq</c>.
        /// </para>
        /// <para>
        /// As a consequence, the maximum score that this scorer can produce is bound by <c>score(float.MaxValue, 1)</c>.
        /// </para>
        /// </summary>
        /// <param name="freq">sloppy term frequency, must be finite and positive</param>
        /// <param name="norm">encoded normalization factor or <c>1</c> if norms are disabled</param>
        /// <returns>document's score</returns>
        public abstract float Score(float freq, long norm);
        /// <summary>
        /// <para>
        /// Return a <see cref="Lucene.Search.Similarities.Similarity.IBulkSimScorer"/> that produces the exact same scores as this <see cref="Lucene.Search.Similarities.Similarity.SimScorer"/>
        /// but is more efficient at bulk-computing scores.
        /// </para>
        /// <para>
        /// <b>NOTE</b>: The returned instance is not thread-safe.
        /// </para>
        /// </summary>
        public virtual IBulkSimScorer AsBulkSimScorer()
        {
            return new DefaultBulkSimScorer(this);
        }

        /// <summary>
        /// Explain the score for a single document
        /// </summary>
        /// <param name="freq">Explanation of how the sloppy term frequency was computed</param>
        /// <param name="norm">encoded normalization factor, as returned by <see cref="Similarity.ComputeNorm"/>, or
        ///     <c>1</c> if norms are disabled</param>
        /// <returns>document's score</returns>
        public virtual Explanation Explain(Explanation freq, long norm)
        {
            return Explanation.Match(Score(freq.GetValue().FloatValue(), norm), "score(freq=" + freq.GetValue() + "), with freq of:", Collections.Singleton(freq));
        }
    }

    /// <summary>
    /// Specialization of <see cref="SimScorer"/> for bulk-computation of scores.
    /// </summary>
    public interface IBulkSimScorer
    {
        /// <summary>
        /// <para>
        /// Bulk computation of scores. For each index <c>i</c> in [0, size), scores[i] is computed as
        /// score(freqs[i], norms[i]). The default implementation does the following:
        /// </para>
        /// <code>
        /// for (int i = 0; i &lt; size; ++i) {
        ///   scores[i] = score(freqs[i], norms[i]);
        /// }
        /// </code>
        /// <para>
        /// <b>NOTE</b>: It is legal to pass the same <c>freqs</c> and <c>scores</c> arrays.
        /// </para>
        /// </summary>
        void Score(int size, float[] freqs, long[] norms, float[] scores);
    }

    private class DefaultBulkSimScorer : IBulkSimScorer
    {
        private readonly Similarity.SimScorer scorer;
        internal DefaultBulkSimScorer(Similarity.SimScorer scorer)
        {
            this.scorer = Objects.RequireNonNull(scorer);
        }

        public virtual void Score(int size, float[] freqs, long[] norms, float[] scores)
        {
            for (int i = 0; i < size; ++i)
            {
                scores[i] = scorer.Score(freqs[i], norms[i]);
            }
        }
    }
}
