using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Comparators;

/// <summary>
/// Comparator based on <c>double.Compare</c> for <c>numHits</c>. This comparator provides a
/// skipping functionality - an iterator that can skip over non-competitive documents.
/// </summary>
public class DoubleComparator : NumericComparator<double>
{
    private readonly double[] values;
    protected double topValue;
    protected internal double bottom;
    public DoubleComparator(int numHits, string field, double? missingValue, bool reverse, Pruning pruning) : base(field, missingValue != null ? missingValue.Value : 0.0, reverse, pruning, sizeof(double))
    {
        values = new double[numHits];
    }

    public override int Compare(int slot1, int slot2)
    {
        return DoubleUtils.Compare(values[slot1], values[slot2]);
    }

    public override void SetTopValue(double value)
    {
        base.SetTopValue(value);
        topValue = value;
    }

    public override double GetValue(int slot)
    {
        return values[slot];
    }

    protected override long MissingValueAsComparableLong => NumericUtils.DoubleToSortableLong(missingValue);

    protected override long SortableBytesToLong(byte[] bytes)
    {
        return NumericUtils.SortableBytesToLong(bytes, 0);
    }

    public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        return new DoubleLeafComparator(context, this, false);
    }

    /// <summary>
    /// Leaf comparator for <see cref="Lucene.Search.Comparators.DoubleComparator"/> that provides skipping functionality
    /// </summary>
    public class DoubleLeafComparator : NumericLeafComparator
    {
        public DoubleLeafComparator(LeafReaderContext context, DoubleComparator pclass, bool delayInit) : base(context, pclass, true)
        {
            this.pclass = pclass;
            if (!delayInit)
                workaroundInit();
        }

        private double GetValueForDoc(int doc)
        {
            if (docValues.AdvanceExact(doc))
            {
                return BitConverter.Int64BitsToDouble(docValues.LongValue);
            }
            else
            {
                return this.pclass.missingValue;
            }
        }

        public override void SetBottom(int slot)
        {
            this.pclass.bottom = this.pclass.values[slot];
            base.SetBottom(slot);
        }

        public override int CompareBottom(int doc)
        {
            return DoubleUtils.Compare(this.pclass.bottom, GetValueForDoc(doc));
        }

        public override int CompareTop(int doc)
        {
            return DoubleUtils.Compare(this.pclass.topValue, GetValueForDoc(doc));
        }

        public override void Copy(int slot, int doc)
        {
            this.pclass.values[slot] = GetValueForDoc(doc);
            base.Copy(slot, doc);
        }

        protected internal override long BottomAsComparableLong => NumericUtils.DoubleToSortableLong(this.pclass.bottom);

        protected internal override long TopAsComparableLong => NumericUtils.DoubleToSortableLong(this.pclass.topValue);

        internal override bool ComparesLongs => GetType() == typeof(DoubleLeafComparator);

        internal override void ToComparableLongs(Span<long> values)
        {
            foreach (ref long value in values)
            {
                value = NumericUtils.SortableDoubleBits(value);
            }
        }

        private readonly DoubleComparator pclass;
    }
}
