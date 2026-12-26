using Lucene.Util;

namespace Lucene.Search.Similarities;

/// <summary>
/// <para>
/// Implementation of <see cref="Similarity"/> with the Vector Space Model.
/// </para>
/// <para>
/// Expert: Scoring API.
/// </para>
/// <para>
/// TFIDFSimilarity defines the components of Lucene scoring. Overriding computation of these
/// components is a convenient way to alter Lucene scoring.
/// </para>
/// <para>
/// Suggested reading: <see href="http://nlp.stanford.edu/IR-book/html/htmledition/queries-as-vectors-1.html">Introduction To
/// Information Retrieval, Chapter 6</see>.
/// </para>
/// <para>
/// The following describes how Lucene scoring evolves from underlying information retrieval
/// models to (efficient) implementation. We first brief on <i>VSM Score</i>, then derive from it
/// <i>Lucene's Conceptual Scoring Formula</i>, from which, finally, evolves <i>Lucene's Practical
/// Scoring Function</i> (the latter is connected directly with Lucene classes and methods).
/// </para>
/// <para>
/// Lucene combines <see href="http://en.wikipedia.org/wiki/Standard_Boolean_model">Boolean model
/// (BM) of Information Retrieval</see> with <see href="http://en.wikipedia.org/wiki/Vector_Space_Model">Vector Space Model (VSM) of Information Retrieval</see> - documents "approved" by BM are scored by
/// VSM.
/// </para>
/// <para>
/// In VSM, documents and queries are represented as weighted vectors in a multi-dimensional
/// space, where each distinct index term is a dimension, and weights are <see href="http://en.wikipedia.org/wiki/Tfidf">Tf-idf</see> values.
/// </para>
/// <para>
/// VSM does not require weights to be <i>Tf-idf</i> values, but <i>Tf-idf</i> values are believed
/// to produce search results of high quality, and so Lucene is using <i>Tf-idf</i>. <i>Tf</i> and
/// <i>Idf</i> are described in more detail below, but for now, for completion, let's just say that
/// for given term <i>t</i> and document (or query) <i>x</i>, <i>Tf(t,x)</i> varies with the number
/// of occurrences of term <i>t</i> in <i>x</i> (when one increases so does the other) and
/// <i>idf(t)</i> similarly varies with the inverse of the number of index documents containing term
/// <i>t</i>.
/// </para>
/// <para>
/// <i>VSM score</i> of document <i>d</i> for query <i>q</i> is the <see href="http://en.wikipedia.org/wiki/Cosine_similarity">Cosine Similarity</see> of the weighted query
/// vectors <i>V(q)</i> and <i>V(d)</i>: <br/>
///  <br/>
///
/// <para><b>formatting only</b></para>
/// </para>
/// <list type="table">
/// <item>
/// <term>&lt;table class="padding1" style="border-spacing: 0px; border-collapse: separate; border: 1px solid; margin-left:auto; margin-right:auto"&gt;
///      &lt;caption&gt;formatting only&lt;/caption&gt;
///      &lt;tr&gt;&lt;td&gt;
///      &lt;table class="padding2" style="border-spacing: 2px; border-collapse: separate; border: 0; margin-left:auto; margin-right:auto"&gt;
///        &lt;caption&gt;cosine similarity formula&lt;/caption&gt;
///        &lt;tr&gt;
///          &lt;td style="vertical-align: middle; text-align: right" rowspan="1"&gt;
///            cosine-similarity(q,d)   =</term>
/// <description>&lt;table&gt;
///               &lt;caption&gt;cosine similarity formula&lt;/caption&gt;
///               &lt;tr&gt;&lt;td style="text-align: center"&gt;&lt;small&gt;V(q) · V(d)&lt;/small&gt;</description>
/// </item>
/// <item>
/// <term>–––––––––</term>
/// </item>
/// <item>
/// <term>&lt;small&gt;|V(q)| |V(d)|&lt;/small&gt;</term>
/// </item>
/// </list>
/// <para>
///          &lt;/td&gt;
///        &lt;/tr&gt;
///      &lt;/table&gt;
///      &lt;/td&gt;&lt;/tr&gt;
///    &lt;/table&gt;
///    &lt;/td&gt;&lt;/tr&gt;
///    &lt;tr&gt;&lt;td&gt;
///    <b>VSM Score</b>
///    &lt;/td&gt;&lt;/tr&gt;
///  &lt;/table&gt;
///
/// <br/>
///  <br/>
/// Where <i>V(q)</i> · <i>V(d)</i> is the <see href="http://en.wikipedia.org/wiki/Dot_product">dot product</see> of the weighted vectors, and
/// <i>|V(q)|</i> and <i>|V(d)|</i> are their <see href="http://en.wikipedia.org/wiki/Euclidean_norm#Euclidean_norm">Euclidean norms</see>.
/// </para>
/// <para>
/// Note: the above equation can be viewed as the dot product of the normalized weighted vectors,
/// in the sense that dividing <i>V(q)</i> by its euclidean norm is normalizing it to a unit vector.
/// </para>
/// <para>
/// Lucene refines <i>VSM score</i> for both search quality and usability:
/// </para>
/// <list type="bullet">
/// <item><description>Normalizing <i>V(d)</i> to the unit vector is known to be problematic in that it removes
///       all document length information. For some documents removing this info is probably ok, e.g.
///       a document made by duplicating a certain paragraph <i>10</i> times, especially if that
///       paragraph is made of distinct terms. But for a document which contains no duplicated
///       paragraphs, this might be wrong. To avoid this problem, a different document length
///       normalization factor is used, which normalizes to a vector equal to or larger than the unit
///       vector: <i>doc-len-norm(d)</i>.</description></item>
/// <item><description>At indexing, users can specify that certain documents are more important than others, by
///       assigning a document boost. For this, the score of each document is also multiplied by its
///       boost value <i>doc-boost(d)</i>.</description></item>
/// <item><description>Lucene is field based, hence each query term applies to a single field, document length
///       normalization is by the length of the certain field, and in addition to document boost
///       there are also document fields boosts.</description></item>
/// <item><description>The same field can be added to a document during indexing several times, and so the boost
///       of that field is the multiplication of the boosts of the separate additions (or parts) of
///       that field within the document.</description></item>
/// <item><description>At search time users can specify boosts to each query, sub-query, and each query term,
///       hence the contribution of a query term to the score of a document is multiplied by the
///       boost of that query term <i>query-boost(q)</i>.</description></item>
/// <item><description>A document may match a multi term query without containing all the terms of that query
///       (this is correct for some of the queries).</description></item>
/// </list>
/// <para>
/// Under the simplifying assumption of a single field in the index, we get <i>Lucene's Conceptual
/// scoring formula</i>: <br/>
///  <br/>
///
/// <para><b>formatting only</b></para>
/// </para>
/// <list type="table">
/// <item>
/// <term>&lt;table class="padding1" style="border-spacing: 0px; border-collapse: separate; border: 1px solid; margin-left:auto; margin-right:auto"&gt;
///      &lt;caption&gt;formatting only&lt;/caption&gt;
///      &lt;tr&gt;&lt;td&gt;
///      &lt;table class="padding2" style="border-spacing: 2px; border-collapse: separate; border: 0; margin-left:auto; margin-right:auto"&gt;
///        &lt;caption&gt;formatting only&lt;/caption&gt;
///        &lt;tr&gt;
///          &lt;td style="vertical-align: middle; text-align: right" rowspan="1"&gt;
///            score(q,d)   =
///            &lt;span style="color: #CCCC00"&gt;query-boost(q)&lt;/span&gt; ·</term>
/// <description>&lt;table&gt;
///               &lt;caption&gt;Lucene conceptual scoring formula&lt;/caption&gt;
///               &lt;tr&gt;&lt;td style="text-align: center"&gt;&lt;small&gt;&lt;span style="color: #993399"&gt;V(q) · V(d)&lt;/span&gt;&lt;/small&gt;</description>
/// </item>
/// <item>
/// <term>–––––––––</term>
/// </item>
/// <item>
/// <term>&lt;small&gt;&lt;span style="color: #FF33CC"&gt;|V(q)|&lt;/span&gt;&lt;/small&gt;</term>
/// </item>
/// </list>
/// <para>
///          &lt;/td&gt;
///          &lt;td style="vertical-align: middle; text-align: right" rowspan="1"&gt;
///              ·   &lt;span style="color: #3399FF"&gt;doc-len-norm(d)&lt;/span&gt;
///              ·   &lt;span style="color: #3399FF"&gt;doc-boost(d)&lt;/span&gt;
///          &lt;/td&gt;
///        &lt;/tr&gt;
///      &lt;/table&gt;
///      &lt;/td&gt;&lt;/tr&gt;
///    &lt;/table&gt;
///    &lt;/td&gt;&lt;/tr&gt;
///    &lt;tr&gt;&lt;td&gt;
///    <b>Lucene Conceptual Scoring Formula</b>
///    &lt;/td&gt;&lt;/tr&gt;
///  &lt;/table&gt;
///
/// <br/>
///  <br/>
/// </para>
/// <para>
/// The conceptual formula is a simplification in the sense that (1) terms and documents are
/// fielded and (2) boosts are usually per query term rather than per query.
/// </para>
/// <para>
/// We now describe how Lucene implements this conceptual scoring formula, and derive from it
/// <i>Lucene's Practical Scoring Function</i>.
/// </para>
/// <para>
/// For efficient score computation some scoring components are computed and aggregated in
/// advance:
/// </para>
/// <list type="bullet">
/// <item><description><i>Query-boost</i> for the query (actually for each query term) is known when search
///       starts.</description></item>
/// <item><description>Query Euclidean norm <i>|V(q)|</i> can be computed when search starts, as it is independent
///       of the document being scored. From search optimization perspective, it is a valid question
///       why bother to normalize the query at all, because all scored documents will be multiplied
///       by the same <i>|V(q)|</i>, and hence documents ranks (their order by score) will not be
///       affected by this normalization. There are two good reasons to keep this normalization:
///       <list type="bullet">
/// <item><description>Recall that <see href="http://en.wikipedia.org/wiki/Cosine_similarity">Cosine
///             Similarity</see> can be used find how similar two documents are. One can use Lucene for
///             e.g. clustering, and use a document as a query to compute its similarity to other
///             documents. In this use case it is important that the score of document <i>d3</i> for
///             query <i>d1</i> is comparable to the score of document <i>d3</i> for query <i>d2</i>.
///             In other words, scores of a document for two distinct queries should be comparable.
///             There are other applications that may require this. And this is exactly what
///             normalizing the query vector <i>V(q)</i> provides: comparability (to a certain
///             extent) of two or more queries.</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description>Document length norm <i>doc-len-norm(d)</i> and document boost <i>doc-boost(d)</i> are
///       known at indexing time. They are computed in advance and their multiplication is saved as a
///       single value in the index: <i>norm(d)</i>. (In the equations below, <i>norm(t in d)</i>
///       means <i>norm(field(t) in doc d)</i> where <i>field(t)</i> is the field associated with
///       term <i>t</i>.)</description></item>
/// </list>
///
/// <para>
/// <i>Lucene's Practical Scoring Function</i> is derived from the above. The color codes
/// demonstrate how it relates to those of the <i>conceptual</i> formula:
///
/// <para><b>formatting only</b></para>
/// </para>
/// <list type="table">
/// <item>
/// <term>&lt;table style="border-spacing: 2px; border-collapse: separate; border: 2px solid; margin-left:auto; margin-right:auto"&gt;
///  &lt;caption&gt;formatting only&lt;/caption&gt;
///  &lt;tr&gt;&lt;td&gt;
///   &lt;table class="padding2" style="border-spacing: 2px; border-collapse: separate; border: 0; margin-left:auto; margin-right:auto"&gt;
///   &lt;caption&gt;Lucene conceptual scoring formula&lt;/caption&gt;
///   &lt;tr&gt;
///     &lt;td style="vertical-align: middle; text-align: right" rowspan="1"&gt;
///       score(q,d)   =
///       &lt;span style="font-size: larger"&gt;∑&lt;/span&gt;</term>
/// <description>&lt;span style="font-size: larger"&gt;(&lt;/span&gt;
///       &lt;span style="color: #993399"&gt;tf(t in d)&lt;/span&gt;  ·
///       &lt;span style="color: #993399"&gt;idf(t)&lt;/span&gt;^2  ·
///       &lt;span style="color: #CCCC00"&gt;t.Boost&lt;/span&gt; ·
///       &lt;span style="color: #3399FF"&gt;norm(t,d)&lt;/span&gt;
///       &lt;span style="font-size: larger"&gt;)&lt;/span&gt;</description>
/// </item>
/// <item>
/// <term></term>
/// <description>&lt;small&gt;t in q&lt;/small&gt;</description>
/// <description></description>
/// </item>
/// </list>
/// <para>
///  &lt;/td&gt;&lt;/tr&gt;
///  &lt;/table&gt;
/// &lt;/td&gt;&lt;/tr&gt;
/// &lt;tr&gt;&lt;td&gt;
///  <b>Lucene Practical Scoring Function</b>
/// &lt;/td&gt;&lt;/tr&gt;
/// &lt;/table&gt;
/// </para>
/// <para>
/// where
/// </para>
/// <list type="number">
/// <item><description><b><i>tf(t in d)</i></b> correlates to the term's <i>frequency</i>,
///       defined as the number of times term <i>t</i> appears in the currently scored document
///       <i>d</i>. Documents that have more occurrences of a given term receive a higher score. Note
///       that <i>tf(t in q)</i> is assumed to be <i>1</i> and therefore it does not appear in this
///       equation, However if a query contains twice the same term, there will be two term-queries
///       with that same term and hence the computation would still be correct (although not very
///       efficient). The default computation for <i>tf(t in d)</i> in ClassicSimilarity is:
///       <br/>
///        <br/>
///       <para><b>term frequency computation</b></para>
/// <list type="table">
/// <item>
/// <term>tf(t in d)   =</term>
/// <description>frequency^&lt;span style="font-size: larger"&gt;½&lt;/span&gt;</description>
/// </item>
/// </list>
/// <para>
///       <br/>
///        <br/></para></description></item>
/// <item><description><b><i>idf(t)</i></b> stands for Inverse Document Frequency. This
///       value correlates to the inverse of <i>docFreq</i> (the number of documents in which the
///       term <i>t</i> appears). This means rarer terms give higher contribution to the total score.
///       <i>idf(t)</i> appears for <i>t</i> in both the query and the document, hence it is squared
///       in the equation. The default computation for <i>idf(t)</i> in ClassicSimilarity
///       is: <br/>
///        <br/>
///       <para><b>inverse document frequency computation</b></para>
///
/// <list type="table">
/// <item>
/// <term>idf(t)  =</term>
/// <description>1 + log &lt;span style="font-size: larger"&gt;(&lt;/span&gt;</description>
/// <description>&lt;table&gt;
///               &lt;caption&gt;inverse document frequency computation&lt;/caption&gt;
///               &lt;tr&gt;&lt;td style="text-align: center"&gt;&lt;small&gt;docCount+1&lt;/small&gt;</description>
/// </item>
/// <item>
/// <term>–––––––––</term>
/// </item>
/// <item>
/// <term>&lt;small&gt;docFreq+1&lt;/small&gt;</term>
/// </item>
/// </list>
/// <para>
///          &lt;/td&gt;
///          &lt;td style="vertical-align: middle; text-align: center"&gt;
///            &lt;span style="font-size: larger"&gt;)&lt;/span&gt;
///          &lt;/td&gt;
///        &lt;/tr&gt;
///      &lt;/table&gt;
///       <br/>
///        <br/></para></description></item>
/// <item><description><b><i>t.Boost</i></b> is a search time boost of term
///       <i>t</i> in the query <i>q</i> as specified in the query text (see query
///       syntax), or as set by wrapping with BoostQuery. Notice that there is really no direct API for accessing a boost of one term in
///       a multi term query, but rather multi terms are represented in a query as multi TermQuery objects, and so the boost of a term in the
///       query is accessible by calling the sub-query Boost. <br/>
///        <br/></description></item>
/// <item><description><b><i>norm(t,d)</i></b> is an index-time boost factor that solely
///       depends on the number of tokens of this field in the document, so that shorter fields
///       contribute more to the score.</description></item>
/// </list>
///
/// </summary>
/// <remarks>See <c>Lucene.Index.IndexWriterConfig.SetSimilarity(Similarity)</c></remarks>
/// <seealso cref="Lucene.Search.IndexSearcher.Similarity"/>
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
    /// <para>
    /// Computes a score factor based on a term or phrase's frequency in a document. This value is
    /// multiplied by the <see cref="Idf(long, long)"/> factor for each term in the query and these products
    /// are then summed to form the initial score for a document.
    /// </para>
    /// <para>
    /// Terms and phrases repeated in a document indicate the topic of the document, so
    /// implementations of this method usually return larger values when <c>freq</c> is large,
    /// and smaller values when <c>freq</c> is small.
    /// </para>
    /// </summary>
    /// <param name="freq">the frequency of a term within a document</param>
    /// <returns>a score factor based on a term's within-document frequency</returns>
    public abstract float Tf(float freq);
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
    /// <param name="fieldStats">collection-level statistics</param>
    /// <param name="termStats">term-level statistics for the term</param>
    /// <returns>an <see cref="Lucene.Search.Explanation"/> that includes both an idf score factor and an explanation for
    /// the     term.</returns>
    public virtual Explanation IdfExplain(FieldStats fieldStats, TermStats termStats)
    {
        long df = termStats.DocFreq;
        long docCount = fieldStats.DocCount;
        float idf = Idf(df, docCount);
        return Explanation.Match(idf, "idf(docFreq, docCount)", Explanation.Match(df, "docFreq, number of documents containing term"), Explanation.Match(docCount, "docCount, total number of documents with field"));
    }

    /// <summary>
    /// <para>
    /// Computes a score factor for a phrase.
    /// </para>
    /// <para>
    /// The default implementation sums the idf factor for each term in the phrase.
    /// </para>
    /// </summary>
    /// <param name="fieldStats">collection-level statistics</param>
    /// <param name="termStats">term-level statistics for the terms in the phrase</param>
    /// <returns>an <see cref="Lucene.Search.Explanation"/> that includes both an idf score factor for the phrase and an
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
            idf += idfExplain.Value.FloatValue;
        }

        return Explanation.Match((float)idf, "idf(), sum of:", subs);
    }

    /// <summary>
    /// <para>
    /// Computes a score factor based on a term's document frequency (the number of documents which
    /// contain the term). This value is multiplied by the <see cref="Tf(float)"/> factor for each term in
    /// the query and these products are then summed to form the initial score for a document.
    /// </para>
    /// <para>
    /// Terms that occur in fewer documents are better indicators of topic, so implementations of
    /// this method usually return larger values for rare terms, and smaller values for common terms.
    /// </para>
    /// </summary>
    /// <param name="docFreq">the number of documents which contain the term</param>
    /// <param name="docCount">the total number of documents in the collection</param>
    /// <returns>a score factor based on the term's document frequency</returns>
    public abstract float Idf(long docFreq, long docCount);
    /// <summary>
    /// Compute an index-time normalization value for this field instance.
    /// </summary>
    /// <param name="length">the number of terms in the field, optionally discounting overlaps</param>
    /// <returns>a length normalization value</returns>
    public abstract float LengthNorm(int length);
    /// <summary>
    /// Cache of decoded bytes.
    /// </summary>
    private static readonly int[] LengthTable = new int[256];
    /// <summary>
    /// Default constructor: parameter-free
    /// </summary>
    static TFIDFSimilarity()
    {
        for (int i = 0; i < 256; i++)
        {
            LengthTable[i] = SmallFloat.Byte4ToInt((byte)i);
        }
    }

    public override Similarity.SimScorer GetScorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
    {
        Explanation idf = termStats.Length == 1 ? IdfExplain(fieldStats, termStats[0]) : IdfExplain(fieldStats, termStats);
        float[] normTable = new float[256];
        for (int i = 1; i < 256; ++i)
        {
            float norm = LengthNorm(LengthTable[i]);
            normTable[i] = norm;
        }

        normTable[0] = 1F / normTable[255];
        return new TFIDFScorer(this, boost, idf, normTable);
    }

    /// <summary>
    /// Field statistics for the TF-IDF model. The only statistic of interest to this model is idf.
    /// </summary>
    internal class TFIDFScorer : Similarity.SimScorer
    {
        /// <summary>
        /// The idf and its explanation
        /// </summary>
        private readonly Explanation idf;
        private readonly float boost;
        private readonly float queryWeight;
        internal readonly float[] normTable;
        // tf(f)*weight of the usual frequencies, which TermScorer takes from here instead of calling Score()
        internal readonly float[] rawTable = new float[16];
        public TFIDFScorer(TFIDFSimilarity pclass, float boost, Explanation idf, float[] normTable)
        {
            this.pclass = pclass;
            // TODO: Validate?
            this.idf = idf;
            this.boost = boost;
            this.queryWeight = boost * idf.Value.FloatValue;
            this.normTable = normTable;
            for (int freq = 1; freq < rawTable.Length; freq++)
            {
                rawTable[freq] = pclass.Tf(freq) * queryWeight;
            }
        }

        /// <summary>
        /// Turns frequencies into scores, for documents of which the factors by norm are known.
        /// </summary>
        internal void Score(Span<float> freqs, ReadOnlySpan<float> factors)
        {
            float[] raws = rawTable;
            for (int i = 0; i < freqs.Length; i++)
            {
                uint freq = (uint)freqs[i];
                float raw = freq < (uint)raws.Length ? raws[freq] : this.pclass.Tf(freqs[i]) * queryWeight;
                freqs[i] = raw * factors[i];
            }
        }

        public override float Score(float freq, long norm)
        {
            // compute tf(f)*weight
            float raw = this.pclass.Tf(freq) * queryWeight;
            float normValue = normTable[(int)(norm & 0xFF)];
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
            Explanation tf = Explanation.Match(this.pclass.Tf(freq.Value.FloatValue), "tf(freq=" + freq.Value + "), with freq of:", freq);
            subs.Add(tf);
            float norm = normTable[(int)(encodedNorm & 0xFF)];
            Explanation fieldNorm = Explanation.Match(norm, "fieldNorm");
            subs.Add(fieldNorm);
            return Explanation.Match(queryWeight * tf.Value.FloatValue * norm, "score(freq=" + freq.Value + "), product of:", subs);
        }

        private readonly TFIDFSimilarity pclass;
    }
}
