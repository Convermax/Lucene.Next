using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Comparators;

/// <summary>
/// Comparator based on <c>int.Compare</c> for <c>numHits</c>. This comparator provides a
/// skipping functionality – an iterator that can skip over non-competitive documents.
/// </summary>
public class IntComparator : NumericComparator<int>
{
    private readonly int[] values;
    protected int topValue;
    protected internal int bottom;
    public IntComparator(int numHits, string field, int? missingValue, bool reverse, Pruning pruning) : base(field, missingValue != null ? missingValue.Value : 0, reverse, pruning, sizeof(int))
    {
        values = new int[numHits];
    }

    public override int Compare(int slot1, int slot2)
    {
        return values[slot1].CompareTo(values[slot2]);
    }

    public override void SetTopValue(int value)
    {
        base.SetTopValue(value);
        topValue = value;
    }

    public override int GetValue(int slot)
    {
        return values[slot];
    }

    protected override long MissingValueAsComparableLong => missingValue;

    protected override long SortableBytesToLong(byte[] bytes)
    {
        return NumericUtils.SortableBytesToInt(bytes, 0);
    }

    public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        return new IntLeafComparator(context, this, false);
    }

    /// <summary>
    /// Leaf comparator for <see cref="Lucene.Search.Comparators.IntComparator"/> that provides skipping functionality
    /// </summary>
    public class IntLeafComparator : NumericLeafComparator
    {
        public IntLeafComparator(LeafReaderContext context, IntComparator pclass, bool delayInit) : base(context, pclass, true)
        {
            this.pclass = pclass;
            if (!delayInit)
                workaroundInit();
        }

        private int GetValueForDoc(int doc)
        {
            if (docValues.AdvanceExact(doc))
            {
                return (int)docValues.LongValue;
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
            return this.pclass.bottom.CompareTo(GetValueForDoc(doc));
        }

        public override int CompareTop(int doc)
        {
            return this.pclass.topValue.CompareTo(GetValueForDoc(doc));
        }

        public override void Copy(int slot, int doc)
        {
            this.pclass.values[slot] = GetValueForDoc(doc);
            base.Copy(slot, doc);
        }

        protected internal override long BottomAsComparableLong => this.pclass.bottom;

        protected internal override long TopAsComparableLong => this.pclass.topValue;

        internal override bool ComparesLongs => GetType() == typeof(IntLeafComparator);

        internal override void ToComparableLongs(Span<long> values)
        {
            foreach (ref long value in values)
            {
                value = (int)value;
            }
        }

        private readonly IntComparator pclass;
    }
}
