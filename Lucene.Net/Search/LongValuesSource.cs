using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search.Comparators;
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

namespace Org.Apache.Lucene.Search;
public abstract class LongValuesSource : SegmentCacheable
{
    /// <summary>
    /// Returns a {@link LongValues} instance for the passed-in LeafReaderContext and scores
    /// 
    /// <p>If scores are not needed to calculate the values (ie {@link #needsScores() returns false},
    /// callers may safely pass {@code null} for the {@code scores} parameter.
    /// </summary>
    public abstract Org.Apache.Lucene.Util.LongValues GetValues(LeafReaderContext ctx, DoubleValues scores);
    /// <summary>
    /// Return true if document scores are needed to calculate values
    /// </summary>
    public abstract bool NeedsScores();
    public abstract override int GetHashCode();
    public abstract override bool Equals(object obj);
    public abstract override string ToString();
    /// <summary>
    /// Return a LongValuesSource specialised for the given IndexSearcher
    /// 
    /// <p>Implementations should assume that this will only be called once. IndexSearcher-independent
    /// implementations can just return {@code this}
    /// </summary>
    public abstract LongValuesSource Rewrite(IndexSearcher searcher);
    /// <summary>
    /// Create a sort field based on the value of this producer
    /// </summary>
    /// <param name = "reverse">true if the sort should be decreasing</param>
    public virtual SortField GetSortField(bool reverse)
    {
        return new LongValuesSortField(this, reverse);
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
        private DoubleLongValuesSource(LongValuesSource inner)
        {
            this.inner = inner;
        }

        public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            Org.Apache.Lucene.Util.LongValues v = inner.GetValues(ctx, scores);
            return new AnonymousDoubleValues(v);
        }

        private sealed class AnonymousDoubleValues : DoubleValues
        {
            public override double DoubleValue()
            {
                return (double)(v.LongValue());
            }

            public override bool AdvanceExact(int doc)
            {
                return v.AdvanceExact(doc);
            }

            private readonly Org.Apache.Lucene.Util.LongValues v;
            public AnonymousDoubleValues(Org.Apache.Lucene.Util.LongValues v)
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
            DoubleLongValuesSource that = (DoubleLongValuesSource)(o);
            return Objects.Equals(inner, that.inner);
        }

        public override int GetHashCode()
        {
            return Objects.Hash(inner);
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
    /// <remarks>@lucene.internal</remarks>
    public class ConstantLongValuesSource : LongValuesSource
    {
        private readonly long value;
        private ConstantLongValuesSource(long value)
        {
            this.value = value;
        }

        public override Org.Apache.Lucene.Util.LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
        {
            return new AnonymousOrgApacheLuceneUtilLongValues(this);
        }

        private sealed class AnonymousOrgApacheLuceneUtilLongValues : Org.Apache.Lucene.Util.LongValues
        {
            public long LongValue()
            {
                return this.pclass.value;
            }

            public bool AdvanceExact(int doc)
            {
                return true;
            }

            public override long Get(long index)
            {
                throw new NotImplementedException();
            }

            private readonly ConstantLongValuesSource pclass;
            public AnonymousOrgApacheLuceneUtilLongValues(ConstantLongValuesSource pclass)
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
            ConstantLongValuesSource that = (ConstantLongValuesSource)(o);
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
        private FieldValuesSource(string field)
        {
            this.field = field;
        }

        public override bool Equals(object o)
        {
            if (this == o)
                return true;
            if (o == null || GetType() != o.GetType())
                return false;
            FieldValuesSource that = (FieldValuesSource)(o);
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

        public override Org.Apache.Lucene.Util.LongValues GetValues(LeafReaderContext ctx, DoubleValues scores)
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
        public LongValuesSortField(LongValuesSource producer, bool reverse) : base(producer.ToString(), new LongValuesComparatorSource(producer), reverse)
        {
            this.producer = producer;
        }

        public override void SetMissingValue(object missingValue)
        {
            if (missingValue is Number)
            {
                this.missingValue = missingValue;
                ((LongValuesComparatorSource)(GetComparatorSource())).SetMissingValue(((Number)(missingValue)).LongValue());
            }
            else
            {
                base.SetMissingValue(missingValue);
            }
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

            LongValuesSortField rewritten = new LongValuesSortField(rewrittenSource, reverse);
            if (missingValue != null)
            {
                rewritten.SetMissingValue(missingValue);
            }

            return rewritten;
        }
    }

    private class LongValuesHolder
    {
        internal Org.Apache.Lucene.Util.LongValues values;
    }

    private class LongValuesComparatorSource : FieldComparatorSource
    {
        private readonly LongValuesSource producer;
        private long missingValue;
        public LongValuesComparatorSource(LongValuesSource producer)
        {
            this.producer = producer;
            this.missingValue = 0L;
        }

        internal virtual void SetMissingValue(long missingValue)
        {
            this.missingValue = missingValue;
        }

        public override FieldComparator<long> NewComparator(string fieldname, int numHits, Pruning pruning, bool reversed)
        {
            return new AnonymousLongComparator(numHits, fieldname, missingValue, reversed, Pruning.NONE);
        }

        private sealed class AnonymousLongLeafComparator : LongComparator.LongLeafComparator
        {
            internal LeafReaderContext ctx;
            protected override NumericDocValues GetNumericDocValues(LeafReaderContext context, string field)
            {
                ctx = context;
                return AsNumericDocValues(holder);
            }

            public override void SetScorer(Scorable scorer)
            {
                holder.values = this.pclass.producer.GetValues(ctx, DoubleValuesSource.FromScorer(scorer));
                base.SetScorer(scorer);
            }

            private readonly Org.Apache.Lucene.Index.LeafReaderContext context;
            private readonly AnonymousLongComparator pclass;
            private readonly LongValuesHolder holder;
            public AnonymousLongLeafComparator(Org.Apache.Lucene.Index.LeafReaderContext context, AnonymousLongComparator pclass, LongValuesHolder holder) : base(context)
            {
                this.context = context;
                this.pclass = pclass;
                this.holder = holder;
            }
        }

        private sealed class AnonymousLongComparator : LongComparator
        {
            public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
            {
                LongValuesHolder holder = new LongValuesHolder();
                return new AnonymousLongLeafComparator(context, this, holder);
            }
        }
    }

    private static Org.Apache.Lucene.Util.LongValues ToLongValues(NumericDocValues @in)
    {
        return new AnonymousOrgApacheLuceneUtilLongValues1(@in);
    }

    private sealed class AnonymousOrgApacheLuceneUtilLongValues1 : Org.Apache.Lucene.Util.LongValues
    {
        public long LongValue()
        {
            return @in.LongValue();
        }

        public bool AdvanceExact(int target)
        {
            return @in.AdvanceExact(target);
        }

        public override long Get(long index)
        {
            throw new NotImplementedException();
        }

        private readonly NumericDocValues @in;
        public AnonymousOrgApacheLuceneUtilLongValues1(NumericDocValues @in)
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

    public abstract bool IsCacheable(Org.Apache.Lucene.Index.LeafReaderContext ctx);
}