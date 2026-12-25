using System.Text;
using Lucene.Index;
using Lucene.Search.Comparators;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Base class for producing <see cref="DoubleValues"/>
/// </para>
/// <para>
/// To obtain a <see cref="DoubleValues"/> object for a leaf reader, clients should call <c>Rewrite(IndexSearcher)</c> against the top-level searcher, and then call <c>GetValues(LeafReaderContext, DoubleValues)</c> on the resulting DoubleValuesSource.
/// </para>
/// <para>
/// DoubleValuesSource objects for NumericDocValues fields can be obtained by calling <c>FromDoubleField(string)</c>, <c>FromFloatField(string)</c>, <c>FromIntField(string)</c> or
/// <c>FromLongField(string)</c>, or from <c>FromField(string, LongToDoubleFunction)</c> if
/// special long-to-double encoding is required.
/// </para>
/// <para>
/// Scores may be used as a source for value calculations by wrapping a <see cref="Scorer"/> using
/// <c>FromScorer(Scorable)</c> and passing the resulting DoubleValues to <c>GetValues(LeafReaderContext, DoubleValues)</c>. The scores can then be accessed using the <c>SCORES</c> DoubleValuesSource.
/// </para>
/// </summary>
public abstract class DoubleValuesSource /* : SegmentCacheable*/
{
    /// <summary>
    /// Monotonicity direction of a decoder function
    /// </summary>
    public enum Monotonicity
    {
        /// <summary>
        /// Increasing function
        /// </summary>
        Increasing, /** Decreasing function */ Decreasing, /** Non-monotonic or unknown direction function */ None
    }

    /// <summary>
    /// <para>
    /// Returns a <see cref="DoubleValues"/> instance for the passed-in LeafReaderContext and scores
    /// </para>
    /// <para>
    /// If scores are not needed to calculate the values (ie <see cref="NeedsScores()">returns false</see>,
    /// callers may safely pass <c>null</c> for the <c>scores</c> parameter.
    /// </para>
    /// </summary>
    public abstract DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores);
    /// <summary>
    /// Return true if document scores are needed to calculate values
    /// </summary>
    public abstract bool NeedsScores();
    /// <summary>
    /// An explanation of the value for the named document.
    /// </summary>
    /// <param name="ctx">the readers context to create the <see cref="Explanation"/> for.</param>
    /// <param name="docId">the document's id relative to the given context's reader</param>
    /// <returns>an Explanation for the value</returns>
    /// <exception cref="IOException">if an <see cref="IOException"/> occurs</exception>
    public virtual Explanation Explain(LeafReaderContext ctx, int docId, Explanation scoreExplanation)
    {
        DoubleValues dv = GetValues(ctx, DoubleValuesSource.Constant(scoreExplanation.Value.DoubleValue).GetValues(ctx, null));
        if (dv.AdvanceExact(docId))
            return Explanation.Match(dv.DoubleValue(), this.ToString());
        return Explanation.NoMatch(this.ToString());
    }

    /// <summary>
    /// <para>
    /// Return a DoubleValuesSource specialised for the given IndexSearcher
    /// </para>
    /// <para>
    /// Implementations should assume that this will only be called once. IndexReader-independent
    /// implementations can just return <c>this</c>
    /// </para>
    /// <para>
    /// Queries that use DoubleValuesSource objects should call rewrite() during <see cref="Query.CreateWeight(IndexSearcher, ScoreMode, float)"/> rather than during <see cref="Query.Rewrite(IndexSearcher)"/> to avoid IndexReader reference leakage.
    /// </para>
    /// <para>
    /// For the same reason, implementations that cache references to the IndexSearcher should
    /// return a new object from this method.
    /// </para>
    /// </summary>
    public abstract DoubleValuesSource Rewrite(IndexSearcher reader);
    /// <summary>
    /// Create a sort field based on the value of this producer
    /// </summary>
    /// <param name = "reverse">true if the sort should be decreasing</param>
    public virtual SortField GetSortField(bool reverse)
    {
        return new DoubleValuesSortField(this, reverse, 0);
    }

    /// <summary>
    /// Create a sort field based on the value of this producer
    /// </summary>
    /// <param name = "reverse">true if the sort should be decreasing</param>
    /// <param name = "missingValue">a placeholder to use for documents with no value</param>
    public virtual SortField GetSortField(bool reverse, double missingValue)
    {
        return new DoubleValuesSortField(this, reverse, missingValue);
    }

    public abstract override int GetHashCode();
    public abstract override bool Equals(object obj);
    public abstract override string ToString();
    /// <summary>
    /// Convert to a LongValuesSource by casting the double values to longs
    /// </summary>
    public LongValuesSource ToLongValuesSource()
    {
        return new LongDoubleValuesSource(this);
    }

    /// <summary>
    /// Convert to <see cref="LongValuesSource"/> by calling <c>NumericUtils.DoubleToSortableLong</c>
    /// </summary>
    public LongValuesSource ToSortableLongDoubleValuesSource()
    {
        return new SortableLongDoubleValuesSource(this);
    }

    private class SortableLongDoubleValuesSource : LongValuesSource
    {
        private readonly DoubleValuesSource inner;
        internal SortableLongDoubleValuesSource(DoubleValuesSource inner)
        {
            this.inner = Objects.RequireNonNull(inner);
        }

        public override LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            DoubleValues @in = inner.GetValues(ctx, scores);
            return new AnonymousLongValues(@in);
        }

        private sealed class AnonymousLongValues : LongValues
        {
            public override long LongValue()
            {
                return NumericUtils.DoubleToSortableLong(@in.DoubleValue());
            }

            public override bool AdvanceExact(int doc)
            {
                return @in.AdvanceExact(doc);
            }

            private readonly DoubleValues @in;
            public AnonymousLongValues(DoubleValues @in)
            {
                this.@in = @in;
            }
        }

        public override bool NeedsScores()
        {
            return inner.NeedsScores();
        }

        public override int GetHashCode()
        {
            return inner.GetHashCode();
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            SortableLongDoubleValuesSource that = (SortableLongDoubleValuesSource)o;
            return Objects.Equals(inner, that.inner);
        }

        public override string ToString()
        {
            return "sortableLong(" + inner.ToString() + ")";
        }

        public override LongValuesSource Rewrite(IndexSearcher searcher)
        {
            return inner.Rewrite(searcher).ToLongValuesSource();
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }
    }

    private class LongDoubleValuesSource : LongValuesSource
    {
        private readonly DoubleValuesSource inner;
        internal LongDoubleValuesSource(DoubleValuesSource inner)
        {
            this.inner = inner;
        }

        public override LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            DoubleValues @in = inner.GetValues(ctx, scores);
            return new AnonymousLongValues1(@in);
        }

        private sealed class AnonymousLongValues1 : LongValues
        {
            public override long LongValue()
            {
                return (long)@in.DoubleValue();
            }

            public override bool AdvanceExact(int doc)
            {
                return @in.AdvanceExact(doc);
            }

            private readonly DoubleValues @in;
            public AnonymousLongValues1(DoubleValues @in)
            {
                this.@in = @in;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return inner.IsCacheable(ctx);
        }

        public override bool NeedsScores()
        {
            return inner.NeedsScores();
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            LongDoubleValuesSource that = (LongDoubleValuesSource)o;
            return Objects.Equals(inner, that.inner);
        }

        public override int GetHashCode()
        {
            return inner.GetHashCode();
        }

        public override string ToString()
        {
            return "long(" + inner.ToString() + ")";
        }

        public override LongValuesSource Rewrite(IndexSearcher searcher)
        {
            return inner.Rewrite(searcher).ToLongValuesSource();
        }
    }

    /// <summary>
    /// Returns a DoubleValues instance for computing the vector similarity score per document against
    /// the byte query vector
    /// </summary>
    /// <param name="ctx">the context for which to return the DoubleValues</param>
    /// <param name="queryVector">byte query vector</param>
    /// <param name="vectorField">knn byte field name</param>
    /// <returns>DoubleValues instance</returns>
    /// <exception cref="IOException">if an <see cref="IOException"/> occurs</exception>
    public static DoubleValues SimilarityToQueryVector(LeafReaderContext ctx, byte[] queryVector, string vectorField)
    {
        return new ByteVectorSimilarityValuesSource(queryVector, vectorField).GetValues(ctx, null);
    }

    /// <summary>
    /// Returns a DoubleValues instance for computing the vector similarity score per document against
    /// the float query vector
    /// </summary>
    /// <param name="ctx">the context for which to return the DoubleValues</param>
    /// <param name="queryVector">float query vector</param>
    /// <param name="vectorField">knn float field name</param>
    /// <returns>DoubleValues instance</returns>
    /// <exception cref="IOException">if an <see cref="IOException"/> occurs</exception>
    public static DoubleValues SimilarityToQueryVector(LeafReaderContext ctx, float[] queryVector, string vectorField)
    {
        return new FloatVectorSimilarityValuesSource(queryVector, vectorField).GetValues(ctx, null);
    }

    /// <summary>
    /// Returns a DoubleValues instance for computing the vector similarity score per document against
    /// the float16 query vector
    /// </summary>
    /// <param name="ctx">the context for which to return the DoubleValues</param>
    /// <param name="queryVector">float16 query vector</param>
    /// <param name="vectorField">knn float16 field name</param>
    /// <returns>DoubleValues instance</returns>
    /// <exception cref="IOException">if an <see cref="IOException"/> occurs</exception>
    public static DoubleValues SimilarityToQueryVector(LeafReaderContext ctx, short[] queryVector, string vectorField)
    {
        return new Float16VectorSimilarityValuesSource(queryVector, vectorField).GetValues(ctx, null);
    }

    /// <summary>
    /// Creates a DoubleValuesSource that wraps a generic NumericDocValues field. Assumes no monotonic
    /// direction by default (Monotonicity.NONE).
    /// </summary>
    /// <param name = "field">the field to wrap, must have NumericDocValues</param>
    /// <param name = "decoder">a function to convert the long-valued doc values to doubles</param>
    public static DoubleValuesSource FromField(string field, Func<long, double> decoder)
    {
        return FromField(field, decoder, Monotonicity.None);
    }

    /// <summary>
    /// Creates a DoubleValuesSource that wraps a generic NumericDocValues field
    /// </summary>
    /// <param name = "field">the field to wrap, must have NumericDocValues</param>
    /// <param name = "decoder">a function to convert the long-valued doc values to doubles</param>
    /// <param name = "monotonicity">the monotonicity direction of the decoder function</param>
    public static DoubleValuesSource FromField(string field, Func<long, double> decoder, Monotonicity monotonicity)
    {
        return new FieldValuesSource(field, decoder, monotonicity);
    }

    /// <summary>
    /// Creates a DoubleValuesSource that wraps a double-valued field
    /// </summary>
    public static DoubleValuesSource FromDoubleField(string field)
    {
        return FromField(field, BitConverter.Int64BitsToDouble, Monotonicity.Increasing);
    }

    /// <summary>
    /// Creates a DoubleValuesSource that wraps a float-valued field
    /// </summary>
    public static DoubleValuesSource FromFloatField(string field)
    {
        return FromField(field, (v) => (double)FloatUtils.IntBitsToFloat((int)v), Monotonicity.Increasing);
    }

    /// <summary>
    /// Creates a DoubleValuesSource that wraps a long-valued field
    /// </summary>
    public static DoubleValuesSource FromLongField(string field)
    {
        return FromField(field, (v) => (double)v, Monotonicity.Increasing);
    }

    /// <summary>
    /// Creates a DoubleValuesSource that wraps an int-valued field
    /// </summary>
    public static DoubleValuesSource FromIntField(string field)
    {
        return FromLongField(field);
    }

    /// <summary>
    /// <para>
    /// A DoubleValuesSource that exposes a document's score
    /// </para>
    /// <para>
    /// If this source is used as part of a values calculation, then callers must not pass <c>null</c> as the <see cref="DoubleValues"/> parameter on <see cref="GetValues(LeafReaderContext, DoubleValues)"/>
    /// </para>
    /// </summary>
    public static readonly DoubleValuesSource Scores;
    static DoubleValuesSource()
    {
        Scores = new AnonymousDoubleValuesSource();
    }

    private sealed class AnonymousDoubleValuesSource : DoubleValuesSource
    {
        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            if (Asserts.Enabled && !(scores != null))
                throw new InvalidOperationException("scores!=null");
            return scores;
        }

        public override bool NeedsScores()
        {
            return true;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }

        public override Explanation Explain(LeafReaderContext ctx, int docId, Explanation scoreExplanation)
        {
            return scoreExplanation;
        }

        public override int GetHashCode()
        {
            return 0;
        }

        public override bool Equals(object obj)
        {
            return obj == this;
        }

        public override string ToString()
        {
            return "scores";
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return this;
        }
    }

    /// <summary>
    /// Creates a DoubleValuesSource that always returns a constant value
    /// </summary>
    public static DoubleValuesSource Constant(double value)
    {
        return new ConstantValuesSource(value);
    }

    private class ConstantValuesSource : DoubleValuesSource
    {
        private readonly DoubleValues doubleValues;
        private readonly double value;
        internal ConstantValuesSource(double value)
        {
            this.value = value;
            this.doubleValues = new AnonymousDoubleValues(this);
        }

        private sealed class AnonymousDoubleValues : DoubleValues
        {
            public override double DoubleValue()
            {
                return this.pclass.value;
            }

            public override bool AdvanceExact(int doc)
            {
                return true;
            }

            private readonly ConstantValuesSource pclass;
            public AnonymousDoubleValues(ConstantValuesSource pclass)
            {
                this.pclass = pclass;
            }
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return this;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            return doubleValues;
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override Explanation Explain(LeafReaderContext ctx, int docId, Explanation scoreExplanation)
        {
            return Explanation.Match(value, "constant(" + JavaText.Format(value) + ")");
        }

        public override int GetHashCode()
        {
            return Objects.Hash(value);
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            ConstantValuesSource that = (ConstantValuesSource)o;
            return DoubleUtils.Compare(that.value, value) == 0;
        }

        public override string ToString()
        {
            return "constant(" + JavaText.Format(value) + ")";
        }
    }

    /// <summary>
    /// <para>
    /// Returns a DoubleValues instance that wraps scores returned by a Scorer.
    /// </para>
    /// <para>
    /// Note: If you intend to call <see cref="Scorable.Score()"/> on the provided <c>scorer</c>
    /// separately, you may want to consider wrapping the collector with <see cref="ScoreCachingWrappingScorer.Wrap(ILeafCollector)"/> to avoid computing the actual score multiple
    /// times.
    /// </para>
    /// </summary>
    public static DoubleValues FromScorer(Scorable scorer)
    {
        return new AnonymousDoubleValues1(scorer);
    }

    private sealed class AnonymousDoubleValues1 : DoubleValues
    {
        public override double DoubleValue()
        {
            return scorer.Score();
        }

        public override bool AdvanceExact(int doc)
        {
            return true;
        }

        private readonly Scorable scorer;
        public AnonymousDoubleValues1(Scorable scorer)
        {
            this.scorer = scorer;
        }
    }

    private class FieldValuesSource : DoubleValuesSource
    {
        internal readonly string field;
        internal readonly Func<long, double> decoder;
        internal readonly Monotonicity monotonicity;

        internal FieldValuesSource(string field, Func<long, double> decoder, Monotonicity monotonicity)
        {
            this.field = field;
            this.decoder = decoder;
            this.monotonicity = Objects.RequireNonNull(monotonicity);
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            FieldValuesSource that = (FieldValuesSource)o;
            return Objects.Equals(field, that.field) && Objects.Equals(decoder, that.decoder) && monotonicity == that.monotonicity;
        }

        public override string ToString()
        {
            return "double(" + field + ")";
        }

        public override int GetHashCode()
        {
            return Objects.Hash(field?.GetHashCode() ?? 0, decoder?.GetHashCode() ?? 0, monotonicity);
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            NumericDocValues values = DocValues.GetNumeric(ctx.Reader, field);
            DocValuesSkipper skipper = ctx.Reader.GetDocValuesSkipper(field);
            return new AnonymousDoubleValues2(this, values, skipper);
        }

        private sealed class AnonymousDoubleValues2 : DoubleValues
        {
            public override double DoubleValue()
            {
                return this.pclass.decoder(values.LongValue);
            }

            public override bool AdvanceExact(int target)
            {
                return values.AdvanceExact(target);
            }

            public override int AdvanceShallow(int target)
            {
                if (skipper != null)
                {
                    if (target > skipper.GetMaxDocID(0))
                    {
                        skipper.Advance(target);
                    }

                    return skipper.GetMaxDocID(0);
                }

                return DocIdSetIterator.NoMoreDocs;
            }

            /// <summary>
            /// Return the first level that includes all doc IDs up to <c>upTo</c>, or -1 if there is no
            /// such level.
            /// </summary>
            private int GetLevel(int upTo)
            {
                int maxDocID = skipper.GetMaxDocID(0);
                if (maxDocID == -1 || maxDocID == DocIdSetIterator.NoMoreDocs)
                {
                    // the skipper's values may not be read before it is advanced or after it is exhausted
                    return -1;
                }

                for (int level = 0, numLevels = skipper.NumLevels; level < numLevels; ++level)
                {
                    int skipperUpTo = skipper.GetMaxDocID(level);
                    if (upTo <= skipperUpTo)
                    {
                        return level;
                    }
                }

                return -1;
            }

            public override float GetMaxScore(int upTo)
            {
                if (skipper != null && this.pclass.monotonicity != Monotonicity.None)
                {
                    int level = GetLevel(upTo);
                    if (level >= 0)
                    {
                        long rawBound = (this.pclass.monotonicity == Monotonicity.Increasing) ? skipper.GetMaxValue(level) : skipper.GetMinValue(level);
                        double bound = this.pclass.decoder(rawBound);
                        // Ahead of Java: #17051, the nearest float may be less than the bound
                        float maxScore = (float)bound;
                        return maxScore < bound ? MathUtils.NextUp(maxScore) : maxScore;
                    }
                }

                return float.PositiveInfinity;
            }

            public override float GetMinScore(int upTo)
            {
                if (skipper != null && this.pclass.monotonicity != Monotonicity.None)
                {
                    int level = GetLevel(upTo);
                    if (level >= 0)
                    {
                        long rawBound = (this.pclass.monotonicity == Monotonicity.Increasing) ? skipper.GetMinValue(level) : skipper.GetMaxValue(level);
                        return (float)this.pclass.decoder(rawBound);
                    }
                }

                return float.NegativeInfinity;
            }

            private readonly FieldValuesSource pclass;
            private readonly NumericDocValues values;
            private readonly DocValuesSkipper skipper;
            public AnonymousDoubleValues2(FieldValuesSource pclass, NumericDocValues values, DocValuesSkipper skipper)
            {
                this.pclass = pclass;
                this.values = values;
                this.skipper = skipper;
            }
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, field);
        }

        public override Explanation Explain(LeafReaderContext ctx, int docId, Explanation scoreExplanation)
        {
            DoubleValues values = GetValues(ctx, null);
            if (values.AdvanceExact(docId))
                return Explanation.Match(values.DoubleValue(), this.ToString());
            else
                return Explanation.NoMatch(this.ToString());
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return this;
        }
    }

    private class DoubleValuesSortField : SortField
    {
        internal readonly DoubleValuesSource producer;
        internal DoubleValuesSortField(DoubleValuesSource producer, bool reverse, double missingValue) : base(producer.ToString(), new DoubleValuesComparatorSource(producer, missingValue), reverse)
        {
            this.producer = producer;
        }

        public override bool NeedsScores => producer.NeedsScores();

        public override string ToString()
        {
            StringBuilder buffer = new StringBuilder("<");
            buffer.Append(Field).Append(">");
            if (reverse)
                buffer.Append("!");
            return buffer.ToString();
        }

        public override SortField Rewrite(IndexSearcher searcher)
        {
            DoubleValuesSource rewrittenSource = producer.Rewrite(searcher);
            if (rewrittenSource == producer)
            {
                return this;
            }

            return new DoubleValuesSortField(rewrittenSource, reverse, ((DoubleValuesComparatorSource)ComparatorSource).missingValue);
        }
    }

    private class DoubleValuesHolder
    {
        internal DoubleValues values;
    }

    private class DoubleValuesComparatorSource : IFieldComparatorSource
    {
        private readonly DoubleValuesSource producer;
        internal readonly double missingValue;
        internal DoubleValuesComparatorSource(DoubleValuesSource producer, double missingValue)
        {
            this.producer = producer;
            this.missingValue = missingValue;
        }

        public virtual FieldComparator NewComparator(string fieldname, int numHits, Pruning pruning, bool reversed)
        {
            return new AnonymousDoubleComparator(numHits, fieldname, missingValue, reversed, this);
        }

        private sealed class AnonymousDoubleLeafComparator : DoubleComparator.DoubleLeafComparator
        {
            internal LeafReaderContext ctx;
            protected internal override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
            {
                ctx = context;
                return AsNumericDocValues(holder, DoubleUtils.DoubleToInt64Bits);
            }

            public override void SetScorer(Scorable scorer)
            {
                holder.values = this.pclass.producer.GetValues(ctx, FromScorer(scorer));
                base.SetScorer(scorer);
            }

            private readonly DoubleValuesComparatorSource pclass;
            private readonly DoubleValuesHolder holder;
            public AnonymousDoubleLeafComparator(LeafReaderContext context, DoubleValuesComparatorSource pclass, DoubleValuesHolder holder, DoubleComparator aclass) : base(context, aclass, true)
            {
                this.pclass = pclass;
                this.holder = holder;
                workaroundInit();
            }
        }

        private sealed class AnonymousDoubleComparator : DoubleComparator
        {
            private readonly DoubleValuesComparatorSource pclass;

            public AnonymousDoubleComparator(int numHits, string fieldname, double missingValue, bool reversed, DoubleValuesComparatorSource pclass) : base(numHits, fieldname, missingValue, reversed, Pruning.None)
            {
                this.pclass = pclass;
            }

            public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
            {
                DoubleValuesHolder holder = new DoubleValuesHolder();
                return new AnonymousDoubleLeafComparator(context, pclass, holder, this);
            }
        }
    }

    private static NumericDocValues AsNumericDocValues(DoubleValuesHolder @in, DoubleToLongFunction converter)
    {
        return new AnonymousNumericDocValues(converter, @in);
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        public override long LongValue => converter(@in.values.DoubleValue());

        public override bool AdvanceExact(int target)
        {
            return @in.values.AdvanceExact(target);
        }

        public override int DocID
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int NextDoc()
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        private readonly DoubleToLongFunction converter;
        private readonly DoubleValuesHolder @in;
        public AnonymousNumericDocValues(DoubleToLongFunction converter, DoubleValuesHolder @in)
        {
            this.converter = converter;
            this.@in = @in;
        }
    }

    /// <summary>
    /// Create a DoubleValuesSource that returns the score of a particular query
    /// </summary>
    public static DoubleValuesSource FromQuery(Query query)
    {
        return new QueryDoubleValuesSource(query);
    }

    private class QueryDoubleValuesSource : DoubleValuesSource
    {
        private readonly Query query;
        internal QueryDoubleValuesSource(Query query)
        {
            this.query = query;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            QueryDoubleValuesSource that = (QueryDoubleValuesSource)o;
            return Objects.Equals(query, that.query);
        }

        public override int GetHashCode()
        {
            return query.GetHashCode();
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            throw new NotSupportedException("This DoubleValuesSource must be rewritten");
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return new WeightDoubleValuesSource(searcher.Rewrite(query).CreateWeight(searcher, ScoreMode.Complete, 1F));
        }

        public override string ToString()
        {
            return "score(" + query.ToString() + ")";
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }
    }

    private class WeightDoubleValuesSource : DoubleValuesSource
    {
        private readonly Weight weight;
        internal WeightDoubleValuesSource(Weight weight)
        {
            this.weight = weight;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            Scorer scorer = weight.GetScorer(ctx);
            if (scorer == null)
                return DoubleValues.Empty;
            return new AnonymousDoubleValues3(scorer);
        }

        private sealed class AnonymousDoubleValues3 : DoubleValues
        {
            private readonly TwoPhaseIterator tpi;
            private readonly DocIdSetIterator disi;
            // cache tpi.matches()
            private bool? tpiMatch = null;
            public override double DoubleValue()
            {
                return scorer.Score();
            }

            public override bool AdvanceExact(int doc)
            {
                if (disi.DocID < doc)
                {
                    disi.Advance(doc);
                    tpiMatch = null;
                }

                if (disi.DocID == doc)
                {
                    if (tpi == null)
                    {
                        return true;
                    }
                    else if (tpiMatch == null)
                    {
                        tpiMatch = tpi.Matches();
                    }

                    return tpiMatch.Value;
                }

                return false;
            }

            private readonly Scorer scorer;
            public AnonymousDoubleValues3(Scorer scorer)
            {
                this.scorer = scorer;
                tpi = scorer.GetTwoPhaseIterator();
                disi = (tpi == null) ? scorer.GetIterator() : tpi.approximation;
            }
        }

        public override Explanation Explain(LeafReaderContext ctx, int docId, Explanation scoreExplanation)
        {
            return weight.Explain(ctx, docId);
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return this;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            WeightDoubleValuesSource that = (WeightDoubleValuesSource)o;
            return Objects.Equals(weight, that.weight);
        }

        public override int GetHashCode()
        {
            return weight.GetHashCode();
        }

        public override string ToString()
        {
            return "score(" + weight.parentQuery.ToString() + ")";
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false;
        }
    }

    public abstract bool IsCacheable(LeafReaderContext ctx);
}
