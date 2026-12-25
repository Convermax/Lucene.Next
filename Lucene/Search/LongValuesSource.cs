using System.Text;
using Lucene.Index;
using Lucene.Search.Comparators;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Base class for producing <see cref="LongValues"/>
/// </para>
/// <para>
/// To obtain a <see cref="LongValues"/> object for a leaf reader, clients should call <c>Rewrite(IndexSearcher)</c> against the top-level searcher, and then <c>GetValues(LeafReaderContext, DoubleValues)</c>.
/// </para>
/// <para>
/// LongValuesSource objects for long and int-valued NumericDocValues fields can be obtained by
/// calling <c>FromLongField(string)</c> and <c>FromIntField(string)</c>.
/// </para>
/// <para>
/// To obtain a LongValuesSource from a float or double-valued NumericDocValues field, use <see cref="DoubleValuesSource.FromFloatField(string)"/> or <see cref="DoubleValuesSource.FromDoubleField(string)"/>
/// and then call <see cref="DoubleValuesSource.ToLongValuesSource()"/>.
/// </para>
/// </summary>
public abstract class LongValuesSource /*: SegmentCacheable*/
{
    /// <summary>
    /// <para>
    /// Returns a <see cref="LongValues"/> instance for the passed-in LeafReaderContext and scores
    /// </para>
    /// <para>
    /// If scores are not needed to calculate the values (ie <see cref="NeedsScores()">returns false</see>,
    /// callers may safely pass <c>null</c> for the <c>scores</c> parameter.
    /// </para>
    /// </summary>
    public abstract LongValues GetValues(LeafReaderContext ctx, DoubleValues scores);
    /// <summary>
    /// Return true if document scores are needed to calculate values
    /// </summary>
    public abstract bool NeedsScores();
    public abstract override int GetHashCode();
    public abstract override bool Equals(object obj);
    public abstract override string ToString();
    /// <summary>
    /// <para>
    /// Return a LongValuesSource specialised for the given IndexSearcher
    /// </para>
    /// <para>
    /// Implementations should assume that this will only be called once. IndexSearcher-independent
    /// implementations can just return <c>this</c>
    /// </para>
    /// </summary>
    public abstract LongValuesSource Rewrite(IndexSearcher searcher);
    /// <summary>
    /// Create a sort field based on the value of this producer
    /// </summary>
    /// <param name = "reverse">true if the sort should be decreasing</param>
    public virtual SortField GetSortField(bool reverse)
    {
        return new LongValuesSortField(this, reverse, 0);
    }

    /// <summary>
    /// Create a sort field based on the value of this producer
    /// </summary>
    /// <param name = "reverse">true if the sort should be decreasing</param>
    /// <param name = "missingValue">a placeholder to use for documents with no value</param>
    public virtual SortField GetSortField(bool reverse, long missingValue)
    {
        return new LongValuesSortField(this, reverse, missingValue);
    }

    /// <summary>
    /// Convert to a DoubleValuesSource by casting long values to doubles
    /// </summary>
    public virtual DoubleValuesSource ToDoubleValuesSource()
    {
        return new DoubleLongValuesSource(this);
    }

    private class DoubleLongValuesSource : DoubleValuesSource
    {
        private readonly LongValuesSource inner;
        internal DoubleLongValuesSource(LongValuesSource inner)
        {
            this.inner = inner;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            LongValues v = inner.GetValues(ctx, scores);
            return new AnonymousDoubleValues(v);
        }

        private sealed class AnonymousDoubleValues : DoubleValues
        {
            public override double DoubleValue()
            {
                return (double)v.LongValue();
            }

            public override bool AdvanceExact(int doc)
            {
                return v.AdvanceExact(doc);
            }

            private readonly LongValues v;
            public AnonymousDoubleValues(LongValues v)
            {
                this.v = v;
            }
        }

        public override DoubleValuesSource Rewrite(IndexSearcher searcher)
        {
            return inner.Rewrite(searcher).ToDoubleValuesSource();
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return inner.IsCacheable(ctx);
        }

        public override string ToString()
        {
            return "double(" + inner.ToString() + ")";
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
            DoubleLongValuesSource that = (DoubleLongValuesSource)o;
            return Objects.Equals(inner, that.inner);
        }

        public override int GetHashCode()
        {
            return inner.GetHashCode();
        }
    }

    /// <summary>
    /// Creates a LongValuesSource that wraps a long-valued field
    /// </summary>
    public static LongValuesSource FromLongField(string field)
    {
        return new FieldValuesSource(field);
    }

    /// <summary>
    /// Creates a LongValuesSource that wraps an int-valued field
    /// </summary>
    public static LongValuesSource FromIntField(string field)
    {
        return FromLongField(field);
    }

    /// <summary>
    /// Creates a LongValuesSource that always returns a constant value
    /// </summary>
    public static LongValuesSource Constant(long value)
    {
        return new ConstantLongValuesSource(value);
    }

    /// <summary>
    /// A ConstantLongValuesSource that always returns a constant value
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public class ConstantLongValuesSource : LongValuesSource
    {
        private readonly long value;
        internal ConstantLongValuesSource(long value)
        {
            this.value = value;
        }

        public override LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            return new AnonymousLongValues(this);
        }

        private sealed class AnonymousLongValues : LongValues
        {
            public override long LongValue()
            {
                return this.pclass.value;
            }

            public override bool AdvanceExact(int doc)
            {
                return true;
            }

            private readonly ConstantLongValuesSource pclass;
            public AnonymousLongValues(ConstantLongValuesSource pclass)
            {
                this.pclass = pclass;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }

        public override bool NeedsScores()
        {
            return false;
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
            ConstantLongValuesSource that = (ConstantLongValuesSource)o;
            return value == that.value;
        }

        public override string ToString()
        {
            return "constant(" + value + ")";
        }

        public override LongValuesSource Rewrite(IndexSearcher searcher)
        {
            return this;
        }

        /// <summary>
        /// Get the constant value.
        /// </summary>
        public virtual long GetValue()
        {
            return value;
        }
    }

    private class FieldValuesSource : LongValuesSource
    {
        internal readonly string field;
        internal FieldValuesSource(string field)
        {
            this.field = field;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            FieldValuesSource that = (FieldValuesSource)o;
            return Objects.Equals(field, that.field);
        }

        public override string ToString()
        {
            return "long(" + field + ")";
        }

        public override int GetHashCode()
        {
            return Objects.Hash(field);
        }

        public override LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            NumericDocValues values = DocValues.GetNumeric(ctx.Reader(), field);
            return ToLongValues(values);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return DocValues.IsCacheable(ctx, field);
        }

        public override bool NeedsScores()
        {
            return false;
        }

        public override LongValuesSource Rewrite(IndexSearcher searcher)
        {
            return this;
        }
    }

    private class LongValuesSortField : SortField
    {
        internal readonly LongValuesSource producer;
        public LongValuesSortField(LongValuesSource producer, bool reverse, long missingValue) : base(producer.ToString(), new LongValuesComparatorSource(producer, missingValue), reverse)
        {
            this.producer = producer;
        }

        public override bool NeedsScores()
        {
            return producer.NeedsScores();
        }

        public override string ToString()
        {
            StringBuilder buffer = new StringBuilder("<");
            buffer.Append(GetField()).Append(">");
            if (reverse)
                buffer.Append("!");
            return buffer.ToString();
        }

        public override SortField Rewrite(IndexSearcher searcher)
        {
            LongValuesSource rewrittenSource = producer.Rewrite(searcher);
            if (producer == rewrittenSource)
            {
                return this;
            }

            return new LongValuesSortField(rewrittenSource, reverse, ((LongValuesComparatorSource)GetComparatorSource()).missingValue);
        }
    }

    private class LongValuesHolder
    {
        internal LongValues values;
    }

    private class LongValuesComparatorSource : IFieldComparatorSource
    {
        private readonly LongValuesSource producer;
        internal readonly long missingValue;
        public LongValuesComparatorSource(LongValuesSource producer, long missingValue)
        {
            this.producer = producer;
            this.missingValue = missingValue;
        }

        public virtual FieldComparator NewComparator(string fieldname, int numHits, Pruning pruning, bool reversed)
        {
            return new AnonymousLongComparator(numHits, fieldname, missingValue, reversed, this);
        }

        private sealed class AnonymousLongLeafComparator : LongComparator.LongLeafComparator
        {
            internal LeafReaderContext ctx;
            protected internal override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
            {
                ctx = context;
                return AsNumericDocValues(holder);
            }

            public override void SetScorer(Scorable scorer)
            {
                holder.values = this.pclass.producer.GetValues(ctx, DoubleValuesSource.FromScorer(scorer));
                base.SetScorer(scorer);
            }

            private readonly LongValuesComparatorSource pclass;
            private readonly LongValuesHolder holder;
            public AnonymousLongLeafComparator(LeafReaderContext context, LongValuesComparatorSource pclass, LongValuesHolder holder, LongComparator aclass) : base(context, aclass, true)
            {
                this.pclass = pclass;
                this.holder = holder;
                workaroundInit();
            }
        }

        private sealed class AnonymousLongComparator : LongComparator
        {
            private readonly LongValuesComparatorSource pclass;

            public AnonymousLongComparator(int numHits, string fieldname, long missingValue, bool reversed, LongValuesComparatorSource pclass) : base(numHits, fieldname, missingValue, reversed, Pruning.NONE)
            {
                this.pclass = pclass;
            }

            public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
            {
                LongValuesHolder holder = new LongValuesHolder();
                return new AnonymousLongLeafComparator(context, this.pclass, holder, this);
            }
        }
    }

    private static LongValues ToLongValues(NumericDocValues @in)
    {
        return new AnonymousLongValues1(@in);
    }

    private sealed class AnonymousLongValues1 : LongValues
    {
        public override long LongValue()
        {
            return @in.LongValue();
        }

        public override bool AdvanceExact(int target)
        {
            return @in.AdvanceExact(target);
        }

        private readonly NumericDocValues @in;
        public AnonymousLongValues1(NumericDocValues @in)
        {
            this.@in = @in;
        }
    }

    private static NumericDocValues AsNumericDocValues(LongValuesHolder @in)
    {
        return new AnonymousNumericDocValues(@in);
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        public override long LongValue()
        {
            return @in.values.LongValue();
        }

        public override bool AdvanceExact(int target)
        {
            return @in.values.AdvanceExact(target);
        }

        public override int DocID()
        {
            throw new NotSupportedException();
        }

        public override int NextDoc()
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            throw new NotSupportedException();
        }

        private readonly LongValuesHolder @in;
        public AnonymousNumericDocValues(LongValuesHolder @in)
        {
            this.@in = @in;
        }
    }

    public abstract bool IsCacheable(LeafReaderContext ctx);
}
