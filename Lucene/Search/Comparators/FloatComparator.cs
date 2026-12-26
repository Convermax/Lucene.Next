using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Comparators;

/// <summary>
/// Comparator based on <c>float.Compare</c> for <c>numHits</c>. This comparator provides a
/// skipping functionality – an iterator that can skip over non-competitive documents.
/// </summary>
public class FloatComparator : NumericComparator<float>
{
    private readonly float[] values;
    protected float topValue;
    protected internal float bottom;
    public FloatComparator(int numHits, string field, float? missingValue, bool reverse, Pruning pruning) : base(field, missingValue != null ? missingValue.Value : 0.0F, reverse, pruning, sizeof(float))
    {
        values = new float[numHits];
    }

    public override int Compare(int slot1, int slot2)
    {
        return FloatUtils.Compare(values[slot1], values[slot2]);
    }

    public override void SetTopValue(float value)
    {
        base.SetTopValue(value);
        topValue = value;
    }

    public override float GetValue(int slot)
    {
        return values[slot];
    }

    protected override long MissingValueAsComparableLong => NumericUtils.FloatToSortableInt(missingValue);

    protected override long SortableBytesToLong(byte[] bytes)
    {
        return NumericUtils.SortableBytesToInt(bytes, 0);
    }

    public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        return new FloatLeafComparator(context, this, false);
    }

    /// <summary>
    /// Leaf comparator for <see cref="FloatComparator"/> that provides skipping functionality
    /// </summary>
    public class FloatLeafComparator : NumericLeafComparator
    {
        public FloatLeafComparator(LeafReaderContext context, FloatComparator pclass, bool delayInit) : base(context, pclass, true)
        {
            this.pclass = pclass;
            if (!delayInit)
                workaroundInit();
        }

        private float GetValueForDoc(int doc)
        {
            if (docValues.AdvanceExact(doc))
            {
                return FloatUtils.IntBitsToFloat((int)docValues.LongValue);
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
            return FloatUtils.Compare(this.pclass.bottom, GetValueForDoc(doc));
        }

        public override int CompareTop(int doc)
        {
            return FloatUtils.Compare(this.pclass.topValue, GetValueForDoc(doc));
        }

        public override void Copy(int slot, int doc)
        {
            this.pclass.values[slot] = GetValueForDoc(doc);
            base.Copy(slot, doc);
        }

        protected internal override long BottomAsComparableLong => NumericUtils.FloatToSortableInt(this.pclass.bottom);

        protected internal override long TopAsComparableLong => NumericUtils.FloatToSortableInt(this.pclass.topValue);

        internal override bool ComparesLongs => GetType() == typeof(FloatLeafComparator);

        internal override void ToComparableLongs(Span<long> values)
        {
            foreach (ref long value in values)
            {
                value = NumericUtils.SortableFloatBits((int)value);
            }
        }

        private readonly FloatComparator pclass;
    }
}
