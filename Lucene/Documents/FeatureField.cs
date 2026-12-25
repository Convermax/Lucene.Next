using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;

namespace Lucene.Documents;

/// <summary>
/// <para>
/// <see cref="Field"/> that can be used to store static scoring factors into documents. This is mostly
/// inspired by the work of Nick Craswell, Stephen Robertson, Hugo Zaragoza and Michael Taylor:
/// Relevance weighting for query independent evidence. Proceedings of the 28th annual international
/// ACM SIGIR conference on Research and development in information retrieval. August 15-19, 2005,
/// Salvador, Brazil.
/// </para>
/// <para>
/// Feature values are internally encoded as term frequencies. Putting feature queries as <c>Lucene.Search.BooleanClause.Occur.SHOULD</c> clauses of a <see cref="BooleanQuery"/> allows to
/// combine query-dependent scores (eg. BM25) with query-independent scores using a linear
/// combination. The fact that feature values are stored as frequencies also allows search logic to
/// efficiently skip documents that can't be competitive when total hit counts are not requested.
/// This makes it a compelling option compared to storing such factors eg. in a doc-value field.
/// </para>
/// <para>
/// This field may only store factors that are positively correlated with the final score, like
/// pagerank. In case of factors that are inversely correlated with the score like url length, the
/// inverse of the scoring factor should be stored, ie. <c>1/urlLength</c>.
/// </para>
/// <para>
/// This field only considers the top 9 significant bits for storage efficiency which allows to
/// store them on 16 bits internally. In practice this limitation means that values are stored with a
/// relative precision of 2^-8 = 0.00390625.
/// </para>
/// <para>
/// Given a scoring factor <c>S &gt; 0</c> and its weight <c>w &gt; 0</c>, there are four ways that S
/// can be turned into a score:
/// </para>
/// <list type="bullet">
/// <item><description>w * log(a + S), with a ≥ 1. This function usually makes sense
///       because the distribution of scoring factors often follows a power law. This is typically
///       the case for pagerank for instance. However the paper suggested that the <c>satu</c> and
///       <c>sigm</c> functions give even better results.</description></item>
/// <item><description>satu(S) = w * S / (S + k), with k &gt; 0. This function is
///       similar to the one used by <see cref="BM25Similarity"/> in order to incorporate term frequency
///       into the final score and produces values between 0 and 1. A value of 0.5 is obtained when S
///       and k are equal.</description></item>
/// <item><description>sigm(S) = w * S&lt;sup&gt;a&lt;/sup&gt; / (S&lt;sup&gt;a&lt;/sup&gt; + k&lt;sup&gt;a&lt;/sup&gt;),
///       with k &gt; 0, a &gt; 0. This function provided even better results than the two above but
///       is also harder to tune due to the fact it has 2 parameters. Like with <c>satu</c>, values
///       are in the 0..1 range and 0.5 is obtained when S and k are equal.</description></item>
/// <item><description>w * S. Expert: This function doesn't apply any transformation to an
///       indexed feature value, and the indexed value itself, multiplied by weight, determines the
///       score. Thus, there is an expectation that a feature value is encoded in the index in a way
///       that makes sense for scoring.</description></item>
/// </list>
/// <para>
/// The constants in the above formulas typically need training in order to compute optimal
/// values. If you don't know where to start, the <c>NewSaturationQuery(string, string)</c> method
/// uses <c>1f</c> as a weight and tries to guess a sensible value for the <c>pivot</c> parameter
/// of the saturation function based on index statistics, which shouldn't perform too bad. Here is an
/// example, assuming that documents have a <see cref="FeatureField"/> called 'features' with values for
/// the 'pagerank' feature.
/// </para>
/// <code>
/// Query query = new BooleanQuery.Builder()
///     .add(new TermQuery(new Term("body", "apache")), Occur.SHOULD)
///     .add(new TermQuery(new Term("body", "lucene")), Occur.SHOULD)
///     .build();
/// Query boost = FeatureField.newSaturationQuery("features", "pagerank");
/// Query boostedQuery = new BooleanQuery.Builder()
///     .add(query, Occur.MUST)
///     .add(boost, Occur.SHOULD)
///     .build();
/// TopDocs topDocs = searcher.search(boostedQuery, 10);
/// </code>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class FeatureField : Field
{
    private static readonly FieldType FIELD_TYPE = new FieldType();
    private static readonly FieldType FIELD_TYPE_STORE_TERM_VECTORS = new FieldType();
    static FeatureField()
    {
        FIELD_TYPE.SetTokenized(false);
        FIELD_TYPE.SetOmitNorms(true);
        FIELD_TYPE.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        FIELD_TYPE_STORE_TERM_VECTORS.SetTokenized(false);
        FIELD_TYPE_STORE_TERM_VECTORS.SetOmitNorms(true);
        FIELD_TYPE_STORE_TERM_VECTORS.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        FIELD_TYPE_STORE_TERM_VECTORS.SetStoreTermVectors(true);
    }

    private float featureValue;
    /// <summary>
    /// Create a feature.
    /// </summary>
    /// <param name = "fieldName">The name of the field to store the information into. All features may be
    ///     stored in the same field.</param>
    /// <param name = "featureName">The name of the feature, eg. 'pagerank`. It will be indexed as a term.</param>
    /// <param name = "featureValue">The value of the feature, must be a positive, finite, normal float.</param>
    public FeatureField(string fieldName, string featureName, float featureValue) : this(fieldName, featureName, featureValue, false)
    {
    }

    /// <summary>
    /// Create a feature.
    /// </summary>
    /// <param name = "fieldName">The name of the field to store the information into. All features may be
    ///     stored in the same field.</param>
    /// <param name = "featureName">The name of the feature, eg. 'pagerank`. It will be indexed as a term.</param>
    /// <param name = "featureValue">The value of the feature, must be a positive, finite, normal float.</param>
    /// <param name = "storeTermVectors">Whether term vectors should be stored.</param>
    public FeatureField(string fieldName, string featureName, float featureValue, bool storeTermVectors) : base(fieldName, featureName, storeTermVectors ? FIELD_TYPE_STORE_TERM_VECTORS : FIELD_TYPE)
    {
        SetFeatureValue(featureValue);
    }

    /// <summary>
    /// Update the feature value of this field.
    /// </summary>
    public void SetFeatureValue(float featureValue)
    {
        if (float.IsFinite(featureValue) == false)
        {
            throw new ArgumentException("featureValue must be finite, got: " + featureValue + " for feature " + fieldsData + " on field " + name);
        }

        if (featureValue < FloatUtils.MIN_NORMAL)
        {
            throw new ArgumentException("featureValue must be a positive normal float, got: " + featureValue + " for feature " + fieldsData + " on field " + name + " which is less than the minimum positive normal float: " + FloatUtils.MIN_NORMAL);
        }

        this.featureValue = featureValue;
    }

    public override TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
    {
        FeatureTokenStream stream;
        if (reuse is FeatureTokenStream fts)
        {
            stream = fts;
        }
        else
        {
            stream = new FeatureTokenStream();
        }

        int freqBits = FloatUtils.FloatToIntBits(featureValue);
        stream.SetValues((string)fieldsData, freqBits >>> 15);
        return stream;
    }

    /// <summary>
    /// This is useful if you have multiple features sharing a name and you want to take action to
    /// deduplicate them.
    /// </summary>
    /// <returns>the feature value of this field.</returns>
    public float GetFeatureValue()
    {
        return featureValue;
    }

    private sealed class FeatureTokenStream : TokenStream
    {
        private readonly ICharTermAttribute termAttribute;
        private readonly ITermFrequencyAttribute freqAttribute;
        private bool used = true;
        private string value = null;
        private int freq = 0;
        internal FeatureTokenStream()
        {
            termAttribute = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            freqAttribute = AddAttribute<ITermFrequencyAttribute>(typeof(ITermFrequencyAttribute));
        }

        /// <summary>
        /// Sets the values
        /// </summary>
        internal void SetValues(string value, int freq)
        {
            this.value = value;
            this.freq = freq;
        }

        public override bool IncrementToken()
        {
            if (used)
            {
                return false;
            }

            ClearAttributes();
            termAttribute.Append(value);
            freqAttribute.SetTermFrequency(freq);
            used = true;
            return true;
        }

        public override void Reset()
        {
            used = false;
        }

        public override void Dispose()
        {
            value = null;
        }
    }

    internal static readonly int MAX_FREQ = FloatUtils.FloatToIntBits(float.MaxValue) >>> 15;
    internal static float DecodeFeatureValue(float freq)
    {
        if (freq > MAX_FREQ)
        {
            // This is never used in practice but callers of the SimScorer API might
            // occasionally call it on eg. float.MaxValue to compute the max score
            // so we need to be consistent.
            return float.MaxValue;
        }

        // lossless
        int tf = (int)freq;
        int featureBits = tf << 15;
        return FloatUtils.IntBitsToFloat(featureBits);
    }

    internal abstract class FeatureFunction
    {
        internal abstract Similarity.SimScorer Scorer(float w);
        internal abstract Explanation Explain(string field, string feature, float w, int freq);
        internal virtual FeatureField.FeatureFunction Rewrite(IndexSearcher indexSearcher)
        {
            return this;
        }
    }

    internal sealed class LinearFunction : FeatureField.FeatureFunction
    {
        internal override Similarity.SimScorer Scorer(float w)
        {
            return new AnonymousSimScorer(w);
        }

        private sealed class AnonymousBulkSimScorer : Similarity.IBulkSimScorer
        {
            private AnonymousSimScorer pclass;

            public AnonymousBulkSimScorer(AnonymousSimScorer pclass)
            {
                this.pclass = pclass;
            }

            public void Score(int size, float[] freqs, long[] norms, float[] scores)
            {
                for (int i = 0; i < size; ++i)
                {
                    float f = DecodeFeatureValue(freqs[i]);
                    scores[i] = this.pclass.DoScore(f);
                }
            }
        }

        private sealed class AnonymousSimScorer : Similarity.SimScorer
        {
            internal float DoScore(float f)
            {
                return (w * f);
            }

            public override float Score(float freq, long norm)
            {
                float f = DecodeFeatureValue(freq);
                return DoScore(f);
            }

            public override Similarity.IBulkSimScorer AsBulkSimScorer()
            {
                return new AnonymousBulkSimScorer(this);
            }

            private readonly float w;
            public AnonymousSimScorer(float w)
            {
                this.w = w;
            }
        }

        internal override Explanation Explain(string field, string feature, float w, int freq)
        {
            float featureValue = DecodeFeatureValue(freq);
            float score = Scorer(w).Score(freq, 1L);
            return Explanation.Match(score, "Linear function on the " + field + " field for the " + feature + " feature, computed as w * S from:", Explanation.Match(w, "w, weight of this function"), Explanation.Match(featureValue, "S, feature value"));
        }

        public override string ToString()
        {
            return "LinearFunction";
        }

        public override int GetHashCode()
        {
            return GetType().GetHashCode();
        }

        public override bool Equals(object obj)
        {
            if (obj == null || GetType() != obj.GetType())
            {
                return false;
            }

            return true;
        }
    }

    internal sealed class LogFunction : FeatureField.FeatureFunction
    {
        private readonly float scalingFactor;
        internal LogFunction(float a)
        {
            this.scalingFactor = a;
        }

        public override bool Equals(object obj)
        {
            if (obj == null || GetType() != obj.GetType())
            {
                return false;
            }

            LogFunction that = (LogFunction)obj;
            return scalingFactor == that.scalingFactor;
        }

        public override int GetHashCode()
        {
            return scalingFactor.GetHashCode();
        }

        public override string ToString()
        {
            return "LogFunction(scalingFactor=" + JavaText.Format(scalingFactor) + ")";
        }

        internal override Similarity.SimScorer Scorer(float weight)
        {
            return new AnonymousSimScorer1(this, weight);
        }

        private sealed class AnonymousBulkSimScorer1 : Similarity.IBulkSimScorer
        {
            private AnonymousSimScorer1 aclass;

            public AnonymousBulkSimScorer1(AnonymousSimScorer1 aclass)
            {
                this.aclass = aclass;
            }

            public void Score(int size, float[] freqs, long[] norms, float[] scores)
            {
                for (int i = 0; i < size; ++i)
                {
                    float f = DecodeFeatureValue(freqs[i]);
                    scores[i] = this.aclass.DoScore(f);
                }
            }
        }

        private sealed class AnonymousSimScorer1 : Similarity.SimScorer
        {
            internal float DoScore(float f)
            {
                return (float)(weight * Math.Log(this.pclass.scalingFactor + f));
            }

            public override float Score(float freq, long norm)
            {
                float f = DecodeFeatureValue(freq);
                return DoScore(f);
            }

            public override Similarity.IBulkSimScorer AsBulkSimScorer()
            {
                return new AnonymousBulkSimScorer1(this);
            }

            private readonly LogFunction pclass;
            private readonly float weight;
            public AnonymousSimScorer1(LogFunction pclass, float weight)
            {
                this.pclass = pclass;
                this.weight = weight;
            }
        }

        internal override Explanation Explain(string field, string feature, float w, int freq)
        {
            float featureValue = DecodeFeatureValue(freq);
            float score = Scorer(w).Score(freq, 1L);
            return Explanation.Match(score, "Log function on the " + field + " field for the " + feature + " feature, computed as w * log(a + S) from:", Explanation.Match(w, "w, weight of this function"), Explanation.Match(scalingFactor, "a, scaling factor"), Explanation.Match(featureValue, "S, feature value"));
        }
    }

    internal sealed class SaturationFunction : FeatureField.FeatureFunction
    {
        private readonly string field, feature;
        private readonly float? pivot;
        internal SaturationFunction(string field, string feature, float? pivot)
        {
            this.field = field;
            this.feature = feature;
            this.pivot = pivot;
        }

        internal override FeatureField.FeatureFunction Rewrite(IndexSearcher indexSearcher)
        {
            if (pivot != null)
            {
                return base.Rewrite(indexSearcher);
            }

            float newPivot = ComputePivotFeatureValue(indexSearcher, field, feature);
            return new SaturationFunction(field, feature, newPivot);
        }

        public override bool Equals(object obj)
        {
            if (obj == null || GetType() != obj.GetType())
            {
                return false;
            }

            SaturationFunction that = (SaturationFunction)obj;
            return Objects.Equals(field, that.field) && Objects.Equals(feature, that.feature) && Objects.Equals(pivot, that.pivot);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(field.GetHashCode(), feature.GetHashCode(), pivot?.GetHashCode() ?? 0);
        }

        public override string ToString()
        {
            return "SaturationFunction(pivot=" + JavaText.Format(pivot) + ")";
        }

        internal override Similarity.SimScorer Scorer(float weight)
        {
            if (this.pivot == null)
            {
                throw new InvalidOperationException("Rewrite first");
            }

            // unbox
            float pivot = this.pivot.Value;
            return new AnonymousSimScorer2(this, weight);
        }

        private sealed class AnonymousBulkSimScorer2 : Similarity.IBulkSimScorer
        {
            private readonly AnonymousSimScorer2 aclass;

            public AnonymousBulkSimScorer2(AnonymousSimScorer2 aclass)
            {
                this.aclass = aclass;
            }

            public void Score(int size, float[] freqs, long[] norms, float[] scores)
            {
                for (int i = 0; i < size; ++i)
                {
                    float f = DecodeFeatureValue(freqs[i]);
                    scores[i] = this.aclass.DoScore(f);
                }
            }
        }

        private sealed class AnonymousSimScorer2 : Similarity.SimScorer
        {
            internal float DoScore(float f)
            {
                // should be f / (f + k) but we rewrite it to
                // 1 - k / (f + k) to make sure it doesn't decrease
                // with f in spite of rounding
                return weight * (1 - this.pclass.pivot.Value / (f + this.pclass.pivot.Value));
            }

            public override float Score(float freq, long norm)
            {
                float f = DecodeFeatureValue(freq);
                return DoScore(f);
            }

            public override Similarity.IBulkSimScorer AsBulkSimScorer()
            {
                return new AnonymousBulkSimScorer2(this);
            }

            private readonly SaturationFunction pclass;
            private readonly float weight;
            public AnonymousSimScorer2(SaturationFunction pclass, float weight)
            {
                this.pclass = pclass;
                this.weight = weight;
            }
        }

        internal override Explanation Explain(string field, string feature, float weight, int freq)
        {
            float featureValue = DecodeFeatureValue(freq);
            float score = Scorer(weight).Score(freq, 1L);
            return Explanation.Match(score, "Saturation function on the " + field + " field for the " + feature + " feature, computed as w * S / (S + k) from:", Explanation.Match(weight, "w, weight of this function"), Explanation.Match(pivot, "k, pivot feature value that would give a score contribution equal to w/2"), Explanation.Match(featureValue, "S, feature value"));
        }
    }

    internal sealed class SigmoidFunction : FeatureField.FeatureFunction
    {
        private readonly float pivot, a;
        private readonly double pivotPa;
        internal SigmoidFunction(float pivot, float a)
        {
            this.pivot = pivot;
            this.a = a;
            this.pivotPa = Math.Pow(pivot, a);
        }

        public override bool Equals(object obj)
        {
            if (obj == null || GetType() != obj.GetType())
            {
                return false;
            }

            SigmoidFunction that = (SigmoidFunction)obj;
            return pivot == that.pivot && a == that.a;
        }

        public override int GetHashCode()
        {
            int h = pivot.GetHashCode();
            h = 31 * h + a.GetHashCode();
            return h;
        }

        public override string ToString()
        {
            return "SigmoidFunction(pivot=" + JavaText.Format(pivot) + ", a=" + JavaText.Format(a) + ")";
        }

        internal override Similarity.SimScorer Scorer(float weight)
        {
            return new AnonymousSimScorer3(this, weight);
        }

        private sealed class AnonymousBulkSimScorer3 : Similarity.IBulkSimScorer
        {
            private readonly AnonymousSimScorer3 aclass;

            public AnonymousBulkSimScorer3(AnonymousSimScorer3 aclass)
            {
                this.aclass = aclass;
            }

            public void Score(int size, float[] freqs, long[] norms, float[] scores)
            {
                for (int i = 0; i < size; ++i)
                {
                    float f = DecodeFeatureValue(freqs[i]);
                    scores[i] = this.aclass.DoScore(f);
                }
            }
        }

        private sealed class AnonymousSimScorer3 : Similarity.SimScorer
        {
            internal float DoScore(float f)
            {
                // should be f^a / (f^a + k^a) but we rewrite it to
                // 1 - k^a / (f + k^a) to make sure it doesn't decrease
                // with f in spite of rounding
                return (float)(weight * (1 - this.pclass.pivotPa / (Math.Pow(f, this.pclass.a) + this.pclass.pivotPa)));
            }

            public override float Score(float freq, long norm)
            {
                float f = DecodeFeatureValue(freq);
                return DoScore(f);
            }

            public override Similarity.IBulkSimScorer AsBulkSimScorer()
            {
                return new AnonymousBulkSimScorer3(this);
            }

            private readonly SigmoidFunction pclass;
            private readonly float weight;
            public AnonymousSimScorer3(SigmoidFunction pclass, float weight)
            {
                this.pclass = pclass;
                this.weight = weight;
            }
        }

        internal override Explanation Explain(string field, string feature, float weight, int freq)
        {
            float featureValue = DecodeFeatureValue(freq);
            float score = Scorer(weight).Score(freq, 1L);
            return Explanation.Match(score, "Sigmoid function on the " + field + " field for the " + feature + " feature, computed as w * S^a / (S^a + k^a) from:", Explanation.Match(weight, "w, weight of this function"), Explanation.Match(pivot, "k, pivot feature value that would give a score contribution equal to w/2"), Explanation.Match(a, "a, exponent, higher values make the function grow slower before k and faster after k"), Explanation.Match(featureValue, "S, feature value"));
        }
    }

    /// <summary>
    /// Given that IDFs are logs, similarities that incorporate term freq and document length in sane
    /// (ie. saturated) ways should have their score bounded by a log. So we reject weights that are
    /// too high as it would mean that this clause would completely dominate ranking, removing the need
    /// for query-dependent scores.
    /// </summary>
    private static readonly float MAX_WEIGHT = (sizeof(long) * 8);
    /// <summary>
    /// Return a new <see cref="Query"/> that will score documents as <c>weight * S</c> where S is the value
    /// of the static feature.
    /// </summary>
    /// <param name="fieldName">field that stores features</param>
    /// <param name="featureName">name of the feature</param>
    /// <param name="weight">weight to give to this feature, must be in (0,64]</param>
    /// <exception cref="ArgumentException">if weight is not in (0,64]</exception>
    public static Query NewLinearQuery(string fieldName, string featureName, float weight)
    {
        if (weight <= 0 || weight > MAX_WEIGHT)
        {
            throw new ArgumentException("weight must be in (0, " + MAX_WEIGHT + "], got: " + weight);
        }

        Query q = new FeatureQuery(fieldName, featureName, new LinearFunction());
        if (weight != 1F)
        {
            q = new BoostQuery(q, weight);
        }

        return q;
    }

    /// <summary>
    /// Return a new <see cref="Query"/> that will score documents as <c>weight * Math.log(scalingFactor + S)</c> where S is the value of the static feature.
    /// </summary>
    /// <param name="fieldName">field that stores features</param>
    /// <param name="featureName">name of the feature</param>
    /// <param name="weight">weight to give to this feature, must be in (0,64]</param>
    /// <param name="scalingFactor">scaling factor applied before taking the logarithm, must be in [1,
    ///     +Infinity)</param>
    /// <exception cref="ArgumentException">if weight is not in (0,64] or scalingFactor is not in [1,
    ///     +Infinity)</exception>
    public static Query NewLogQuery(string fieldName, string featureName, float weight, float scalingFactor)
    {
        if (weight <= 0 || weight > MAX_WEIGHT)
        {
            throw new ArgumentException("weight must be in (0, " + MAX_WEIGHT + "], got: " + weight);
        }

        if (scalingFactor < 1 || float.IsFinite(scalingFactor) == false)
        {
            throw new ArgumentException("scalingFactor must be >= 1, got: " + scalingFactor);
        }

        Query q = new FeatureQuery(fieldName, featureName, new LogFunction(scalingFactor));
        if (weight != 1F)
        {
            q = new BoostQuery(q, weight);
        }

        return q;
    }

    /// <summary>
    /// Return a new <see cref="Query"/> that will score documents as <c>weight * S / (S + pivot)</c> where
    /// S is the value of the static feature.
    /// </summary>
    /// <param name="fieldName">field that stores features</param>
    /// <param name="featureName">name of the feature</param>
    /// <param name="weight">weight to give to this feature, must be in (0,64]</param>
    /// <param name="pivot">feature value that would give a score contribution equal to weight/2, must be in
    ///     (0, +Infinity)</param>
    /// <exception cref="ArgumentException">if weight is not in (0,64] or pivot is not in (0, +Infinity)</exception>
    public static Query NewSaturationQuery(string fieldName, string featureName, float weight, float pivot)
    {
        return NewSaturationQuery(fieldName, featureName, weight, (float?)pivot);
    }

    /// <summary>
    /// Same as <see cref="NewSaturationQuery(string, string, float, float)"/> but <c>1f</c> is used as a
    /// weight and a reasonably good default pivot value is computed based on index statistics and is
    /// approximately equal to the geometric mean of all values that exist in the index.
    /// </summary>
    /// <param name="fieldName">field that stores features</param>
    /// <param name="featureName">name of the feature</param>
    /// <exception cref="ArgumentException">if weight is not in (0,64] or pivot is not in (0, +Infinity)</exception>
    public static Query NewSaturationQuery(string fieldName, string featureName)
    {
        return NewSaturationQuery(fieldName, featureName, 1F, null);
    }

    private static Query NewSaturationQuery(string fieldName, string featureName, float weight, float? pivot)
    {
        if (weight <= 0 || weight > MAX_WEIGHT)
        {
            throw new ArgumentException("weight must be in (0, " + MAX_WEIGHT + "], got: " + weight);
        }

        if (pivot != null && (pivot <= 0 || pivot is float fl && float.IsNaN(fl)))
        {
            throw new ArgumentException("pivot must be > 0, got: " + pivot);
        }

        Query q = new FeatureQuery(fieldName, featureName, new SaturationFunction(fieldName, featureName, pivot));
        if (weight != 1F)
        {
            q = new BoostQuery(q, weight);
        }

        return q;
    }

    /// <summary>
    /// Return a new <see cref="Query"/> that will score documents as <c>weight * S^a / (S^a + pivot^a)</c>
    /// where S is the value of the static feature.
    /// </summary>
    /// <param name="fieldName">field that stores features</param>
    /// <param name="featureName">name of the feature</param>
    /// <param name="weight">weight to give to this feature, must be in (0,64]</param>
    /// <param name="pivot">feature value that would give a score contribution equal to weight/2, must be in
    ///     (0, +Infinity)</param>
    /// <param name="exp">exponent, higher values make the function grow slower before 'pivot' and faster
    ///     after 'pivot', must be in (0, +Infinity)</param>
    /// <exception cref="ArgumentException">if w is not in (0,64] or either k or a are not in (0,
    ///     +Infinity)</exception>
    public static Query NewSigmoidQuery(string fieldName, string featureName, float weight, float pivot, float exp)
    {
        if (weight <= 0 || weight > MAX_WEIGHT)
        {
            throw new ArgumentException("weight must be in (0, " + MAX_WEIGHT + "], got: " + weight);
        }

        if (pivot <= 0 || float.IsFinite(pivot) == false)
        {
            throw new ArgumentException("pivot must be > 0, got: " + pivot);
        }

        if (exp <= 0 || float.IsFinite(exp) == false)
        {
            throw new ArgumentException("exp must be > 0, got: " + exp);
        }

        Query q = new FeatureQuery(fieldName, featureName, new SigmoidFunction(pivot, exp));
        if (weight != 1F)
        {
            q = new BoostQuery(q, weight);
        }

        return q;
    }

    /// <summary>
    /// Compute a feature value that may be used as the <c>pivot</c> parameter of the <see cref="NewSaturationQuery(string, string, float, float)"/> and <see cref="NewSigmoidQuery(string, string, float, float, float)"/> factory methods. The implementation takes the average of the int bits of
    /// the float representation in practice before converting it back to a float. Given that floats
    /// store the exponent in the higher bits, it means that the result will be an approximation of the
    /// geometric mean of all feature values.
    /// </summary>
    /// <param name="searcher">the <see cref="IndexSearcher"/> to perform the search</param>
    /// <param name="featureField">the field that stores features</param>
    /// <param name="featureName">the name of the feature</param>
    internal static float ComputePivotFeatureValue(IndexSearcher searcher, string featureField, string featureName)
    {
        Term term = new Term(featureField, featureName);
        TermStates states = TermStates.Build(searcher, term, true);
        if (states.DocFreq() == 0)
        {
            // avoid division by 0
            // The return value doesn't matter much here, the term doesn't exist,
            // it will never be used for scoring. Just Make sure to return a legal
            // value.
            return 1;
        }

        float avgFreq = (float)((double)states.TotalTermFreq() / states.DocFreq());
        return DecodeFeatureValue(avgFreq);
    }

    /// <summary>
    /// <para>
    /// Creates a SortField for sorting by the value of a feature.
    /// </para>
    /// <para>
    /// This sort orders documents by descending value of a feature. The value returned in <see cref="FieldDoc"/> for the hits contains a Float instance with the feature value.
    /// </para>
    /// <para>
    /// If a document is missing the field, then it is treated as having a value of <c>0.0f</c>.
    /// </para>
    /// </summary>
    /// <param name="field">field name. Must not be null.</param>
    /// <param name="featureName">feature name. Must not be null.</param>
    /// <returns>SortField ordering documents by the value of the feature</returns>
    /// <exception cref="NullReferenceException">if <c>field</c> or <c>featureName</c> is null.</exception>
    public static SortField NewFeatureSort(string field, string featureName)
    {
        return new FeatureSortField(field, featureName);
    }

    /// <summary>
    /// Creates a <see cref="DoubleValuesSource"/> instance which can be used to read the values of a feature
    /// from the a <see cref="Lucene.Documents.FeatureField"/> for documents.
    /// </summary>
    /// <param name="field">field name. Must not be null.</param>
    /// <param name="featureName">feature name. Must not be null.</param>
    /// <returns>a <see cref="DoubleValuesSource"/> which can be used to access the values of the feature for
    ///     documents</returns>
    /// <exception cref="NullReferenceException">if <c>field</c> or <c>featureName</c> is null.</exception>
    public static DoubleValuesSource NewDoubleValues(string field, string featureName)
    {
        return new FeatureDoubleValuesSource(field, featureName);
    }
}
