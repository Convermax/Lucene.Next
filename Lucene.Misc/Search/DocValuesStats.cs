using J2N;
using J2N.Collections;
using J2N.IO;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading;
using J2N.Threading.Atomic;
using Lucene.Index;
using Lucene.Util;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Numerics;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using System.Globalization;

namespace Lucene.Misc.Search;


public partial interface IDocValuesStats
{
    void Accumulate(int doc);
    void AddMissing();
    bool Init(LeafReaderContext context);
}
public abstract partial class DocValuesStats<T> : IDocValuesStats
{
    protected int missing = 0;
    protected int count = 0;
    protected readonly string field;
    protected T min;
    protected T max;
    protected DocValuesStats(string field, T initialMin, T initialMax)
    {
        this.field = field;
        this.min = initialMin;
        this.max = initialMax;
    }

    /// <summary>
    /// Called after {@link #accumulate(int)} was processed and verified that the document has a value
    /// for the field. Implementations should update the statistics based on the value of the current
    /// document.
    /// </summary>
    /// <param name = "count">the updated number of documents with value for this field.</param>
    protected abstract void DoAccumulate(int count);
    /// <summary>
    /// Initializes this object with the given reader context. Returns whether stats can be computed
    /// for this segment (i.e. it does have the requested DocValues field).
    /// </summary>
    public abstract bool Init(LeafReaderContext context);
    /// <summary>
    /// Returns whether the given document has a value for the requested DocValues field.
    /// </summary>
    protected abstract bool HasValue(int doc);
    public void Accumulate(int doc)
    {
        if (HasValue(doc))
        {
            ++count;
            DoAccumulate(count);
        }
        else
        {
            ++missing;
        }
    }

    public void AddMissing()
    {
        ++missing;
    }

    /// <summary>
    /// Merges the statistics from {@code other} into this instance. After the call, this instance
    /// reflects the combined statistics of both segments as if they had been collected together.
    /// Subclasses that track additional statistics (e.g. mean, variance, sum) must override this
    /// method, call {@code super.merge(other)}, and combine their own fields accordingly.
    /// </summary>
    /// <param name = "other">the stats instance to merge into this one; must be of the same concrete type</param>
    protected internal virtual void Merge(DocValuesStats<T> other)
    {
        count += other.count;
        missing += other.missing;
        if (other.min != null && (min == null || Comparer<T>.Default.Compare(other.min, min) < 0))
        {
            min = other.min;
        }

        if (other.max != null && (max == null || Comparer<T>.Default.Compare(other.max, max) > 0))
        {
            max = other.max;
        }
    }

    /// <summary>
    /// The field for which these stats were computed.
    /// </summary>
    public string Field()
    {
        return field;
    }

    /// <summary>
    /// The number of documents which have a value of the field.
    /// </summary>
    public int Count()
    {
        return count;
    }

    /// <summary>
    /// The number of documents which do not have a value of the field.
    /// </summary>
    public int Missing()
    {
        return missing;
    }

    /// <summary>
    /// The minimum value of the field. Undefined when {@link #count()} is zero.
    /// </summary>
    public T Min()
    {
        return min;
    }

    /// <summary>
    /// The maximum value of the field. Undefined when {@link #count()} is zero.
    /// </summary>
    public T Max()
    {
        return max;
    }

    /// <summary>
    /// Holds statistics for a numeric DocValues field.
    /// </summary>
    public abstract class NumericDocValuesStats<T> : DocValuesStats<T>
    {
        public double mean = 0.0;
        protected double variance = 0.0;
        protected NumericDocValues ndv;
        protected NumericDocValuesStats(string field, T initialMin, T initialMax) : base(field, initialMin, initialMax)
        {
        }

        public override bool Init(LeafReaderContext context)
        {
            ndv = context.Reader().GetNumericDocValues(field);
            return ndv != null;
        }

        protected override bool HasValue(int doc)
        {
            return ndv.AdvanceExact(doc);
        }

        /// <summary>
        /// The mean of all values of the field.
        /// </summary>
        public double Mean()
        {
            return mean;
        }

        /// <summary>
        /// Returns the variance of all values of the field.
        /// </summary>
        public double Variance()
        {
            int count = Count();
            return count > 0 ? variance / count : 0;
        }

        /// <summary>
        /// Returns the stdev of all values of the field.
        /// </summary>
        public double Stdev()
        {
            return Math.Sqrt(Variance());
        }

        /// <summary>
        /// Returns the sum of values of the field. Note that if the values are large, the {@code sum}
        /// might overflow.
        /// </summary>
        public abstract T Sum();
        protected internal override void Merge(DocValuesStats<T> other)
        {
            NumericDocValuesStats<T> otherStats = (NumericDocValuesStats<T>)(other);
            this.missing += otherStats.Missing();
            if (otherStats.Count() == 0)
            {
                return;
            }

            if (this.Count() == 0)
            {
                this.count = otherStats.Count();
                this.min = otherStats.Min();
                this.max = otherStats.Max();
                this.mean = otherStats.Mean();
                this.variance = otherStats.variance;
                return;
            }

            int totalCount = this.Count() + otherStats.Count();
            double combinedMean = (Convert.ToDouble(Sum(), CultureInfo.InvariantCulture) + Convert.ToDouble(otherStats.Sum(), CultureInfo.InvariantCulture)) / totalCount;
            double targetDelta = this.mean - combinedMean;
            double sourceDelta = otherStats.Mean() - combinedMean;
            this.variance = this.variance + otherStats.variance + targetDelta * targetDelta * this.Count() + sourceDelta * sourceDelta * otherStats.Count();
            this.mean = combinedMean;
            this.count = totalCount;
            if (((IComparable)(otherStats.Min())).CompareTo(Min()) < 0)
            {
                this.min = otherStats.Min();
            }

            if (((IComparable)(otherStats.Max())).CompareTo(Max()) > 0)
            {
                this.max = otherStats.Max();
            }
        }
    }
}
public partial interface IDocValuesStats
{
    /// <summary>
    /// Holds DocValues statistics for a numeric field storing {@code long} values.
    /// </summary>
    public sealed class LongDocValuesStats : DocValuesStats<long>.NumericDocValuesStats<long>
    {
        // To avoid boxing 'long' to 'Long' while the sum is computed, declare it as private variable.
        private long sum = 0;
        public LongDocValuesStats(string field) : base(field, long.MaxValue, long.MinValue)
        {
        }

        protected override void DoAccumulate(int count)
        {
            long val = ndv.LongValue();
            if (val > max)
            {
                max = val;
            }

            if (val < min)
            {
                min = val;
            }

            sum += val;
            double oldMean = mean;
            mean += (val - mean) / count;
            variance += (val - mean) * (val - oldMean);
        }

        public override long Sum()
        {
            return sum;
        }

        protected internal override void Merge(DocValuesStats<long> other)
        {
            base.Merge(other);
            sum += ((NumericDocValuesStats<long>)(other)).Sum();
        }
    }

    /// <summary>
    /// Holds DocValues statistics for a numeric field storing {@code double} values.
    /// </summary>
    public sealed class DoubleDocValuesStats : DocValuesStats<double>.NumericDocValuesStats<double>
    {
        // To avoid boxing 'double' to 'Double' while the sum is computed, declare it as private
        // variable.
        private double sum = 0;
        public DoubleDocValuesStats(string field) : base(field, double.PositiveInfinity, double.NegativeInfinity)
        {
        }

        protected override void DoAccumulate(int count)
        {
            double val = BitConverter.Int64BitsToDouble(ndv.LongValue());
            if (DoubleUtils.Compare(val, max) > 0)
            {
                max = val;
            }

            if (DoubleUtils.Compare(val, min) < 0)
            {
                min = val;
            }

            sum += val;
            double oldMean = mean;
            mean += (val - mean) / count;
            variance += (val - mean) * (val - oldMean);
        }

        public override double Sum()
        {
            return sum;
        }

        protected internal override void Merge(DocValuesStats<double> other)
        {
            base.Merge(other);
            this.sum += ((NumericDocValuesStats<double>)(other)).Sum();
        }
    }
}
public abstract partial class DocValuesStats<T> : IDocValuesStats
{
    /// <summary>
    /// Holds statistics for a sorted-numeric DocValues field.
    /// </summary>
    public abstract class SortedNumericDocValuesStats<T> : DocValuesStats<T>
    {
        protected long valuesCount = 0;
        public double mean = 0.0;
        protected double variance = 0.0;
        protected SortedNumericDocValues sndv;
        protected SortedNumericDocValuesStats(string field, T initialMin, T initialMax) : base(field, initialMin, initialMax)
        {
        }

        public override bool Init(LeafReaderContext context)
        {
            sndv = context.Reader().GetSortedNumericDocValues(field);
            return sndv != null;
        }

        protected override bool HasValue(int doc)
        {
            return sndv.AdvanceExact(doc);
        }

        /// <summary>
        /// The mean of all values of the field.
        /// </summary>
        public double Mean()
        {
            return mean;
        }

        /// <summary>
        /// Returns the variance of all values of the field.
        /// </summary>
        public double Variance()
        {
            int count = Count();
            return count > 0 ? variance / count : 0;
        }

        /// <summary>
        /// Returns the stdev of all values of the field.
        /// </summary>
        public double Stdev()
        {
            return Math.Sqrt(Variance());
        }

        /// <summary>
        /// Returns the total number of values for this field.
        /// </summary>
        public long ValuesCount()
        {
            return valuesCount;
        }

        /// <summary>
        /// Returns the sum of values of the field. Note that if the values are large, the {@code sum}
        /// might overflow.
        /// </summary>
        public abstract T Sum();
        protected internal override void Merge(DocValuesStats<T> other)
        {
            SortedNumericDocValuesStats<T> otherStats = (SortedNumericDocValuesStats<T>)(other);
            this.missing += otherStats.Missing();
            if (otherStats.Count() == 0)
            {
                return;
            }

            if (this.Count() == 0)
            {
                this.count = otherStats.Count();
                this.min = otherStats.Min();
                this.max = otherStats.Max();
                this.mean = otherStats.Mean();
                this.variance = otherStats.variance;
                this.valuesCount = otherStats.ValuesCount();
                return;
            }

            long totalValuesCount = this.valuesCount + otherStats.valuesCount;
            double combinedMean = (Convert.ToDouble(Sum(), CultureInfo.InvariantCulture) + Convert.ToDouble(otherStats.Sum(), CultureInfo.InvariantCulture)) / totalValuesCount;
            double targetDelta = this.mean - combinedMean;
            double sourceDelta = otherStats.Mean() - combinedMean;
            this.variance = this.variance + otherStats.variance + targetDelta * targetDelta * this.valuesCount + sourceDelta * sourceDelta * otherStats.valuesCount;
            this.mean = combinedMean;
            this.valuesCount = totalValuesCount;
            this.count += otherStats.Count();
            if (((IComparable)(otherStats.Min())).CompareTo(Min()) < 0)
            {
                this.min = otherStats.Min();
            }

            if (((IComparable)(otherStats.Max())).CompareTo(Max()) > 0)
            {
                this.max = otherStats.Max();
            }
        }
    }

}
public partial interface IDocValuesStats
{
    /// <summary>
    /// Holds DocValues statistics for a sorted-numeric field storing {@code long} values.
    /// </summary>
    public sealed class SortedLongDocValuesStats : DocValuesStats<long>.SortedNumericDocValuesStats<long>
    {
        // To avoid boxing 'long' to 'Long' while the sum is computed, declare it as private variable.
        private long sum = 0;
        public SortedLongDocValuesStats(string field) : base(field, long.MaxValue, long.MinValue)
        {
        }

        protected override void DoAccumulate(int count)
        {
            int numValues = sndv.DocValueCount();
            while (numValues-- > 0)
            {
                long val = sndv.NextValue();
                if (val > max)
                {
                    max = val;
                }

                if (val < min)
                {
                    min = val;
                }

                sum += val;
                double oldMean = mean;
                // for correct "running average computation", increase valuesCount with each value, rather
                // than once before the
                // loop stats.
                ++valuesCount;
                mean += (val - mean) / valuesCount;
                variance += (val - mean) * (val - oldMean);
            }
        }

        public override long Sum()
        {
            return sum;
        }

        protected internal override void Merge(DocValuesStats<long> other)
        {
            base.Merge(other);
            sum += ((SortedNumericDocValuesStats<long>)(other)).Sum();
        }
    }

    /// <summary>
    /// Holds DocValues statistics for a sorted-numeric field storing {@code double} values.
    /// </summary>
    public sealed class SortedDoubleDocValuesStats : DocValuesStats<double>.SortedNumericDocValuesStats<double>
    {
        // To avoid boxing 'double' to 'Double' while the sum is computed, declare it as private
        // variable.
        private double sum = 0;
        public SortedDoubleDocValuesStats(string field) : base(field, double.PositiveInfinity, double.NegativeInfinity)
        {
        }

        protected override void DoAccumulate(int count)
        {
            int numValues = sndv.DocValueCount();
            while (numValues-- > 0)
            {
                double val = BitConverter.Int64BitsToDouble(sndv.NextValue());
                if (DoubleUtils.Compare(val, max) > 0)
                {
                    max = val;
                }

                if (DoubleUtils.Compare(val, min) < 0)
                {
                    min = val;
                }

                sum += val;
                double oldMean = mean;
                // for correct "running average computation", increase valuesCount with each value, rather
                // than once before the
                // loop stats.
                ++valuesCount;
                mean += (val - mean) / valuesCount;
                variance += (val - mean) * (val - oldMean);
            }
        }

        public override double Sum()
        {
            return sum;
        }

        protected internal override void Merge(DocValuesStats<double> other)
        {
            base.Merge(other);
            this.sum += ((SortedNumericDocValuesStats<double>)(other)).Sum();
        }
    }
    private static BytesRef CopyFrom(BytesRef src, BytesRef dest)
    {
        if (dest == null)
        {
            return BytesRef.DeepCopyOf(src);
        }

        dest.bytes = ArrayUtil.Grow(dest.bytes, src.length);
        Array.Copy(src.bytes, src.offset, dest.bytes, 0, src.length);
        dest.offset = 0;
        dest.length = src.length;
        return dest;
    }

    /// <summary>
    /// Holds statistics for a sorted DocValues field.
    /// </summary>
    public class SortedDocValuesStats : DocValuesStats<BytesRef>
    {
        protected SortedDocValues sdv;
        public SortedDocValuesStats(string field) : base(field, null, null)
        {
        }

        public override bool Init(LeafReaderContext context)
        {
            sdv = context.Reader().GetSortedDocValues(field);
            return sdv != null;
        }

        protected override bool HasValue(int doc)
        {
            return sdv.AdvanceExact(doc);
        }

        protected override void DoAccumulate(int count)
        {
            BytesRef val = sdv.LookupOrd(sdv.OrdValue());
            if (max == null || val.CompareTo(max) > 0)
            {
                max = CopyFrom(val, max);
            }

            if (min == null || val.CompareTo(min) < 0)
            {
                min = CopyFrom(val, min);
            }
        }
    }

    /// <summary>
    /// Holds statistics for a sorted-set DocValues field.
    /// </summary>
    public class SortedSetDocValuesStats : DocValuesStats<BytesRef>
    {
        protected SortedSetDocValues ssdv;
        public SortedSetDocValuesStats(string field) : base(field, null, null)
        {
        }

        public override bool Init(LeafReaderContext context)
        {
            ssdv = context.Reader().GetSortedSetDocValues(field);
            return ssdv != null;
        }

        protected override bool HasValue(int doc)
        {
            return ssdv.AdvanceExact(doc);
        }

        protected override void DoAccumulate(int count)
        {
            for (int i = 0; i < ssdv.DocValueCount(); i++)
            {
                BytesRef val = ssdv.LookupOrd(ssdv.NextOrd());
                if (max == null || val.CompareTo(max) > 0)
                {
                    max = CopyFrom(val, max);
                }

                if (min == null || val.CompareTo(min) < 0)
                {
                    min = CopyFrom(val, min);
                }
            }
        }
    }
}