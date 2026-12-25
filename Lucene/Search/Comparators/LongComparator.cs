using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Comparators;

/// <summary>
/// Comparator based on <c>long.Compare</c> for <c>numHits</c>. This comparator provides a skipping
/// functionality – an iterator that can skip over non-competitive documents.
/// </summary>
public class LongComparator : NumericComparator<long>
{
    private readonly long[] values;
    protected long topValue;
    protected internal long bottom;
    public LongComparator(int numHits, string field, long? missingValue, bool reverse, Pruning pruning) : base(field, missingValue != null ? missingValue.Value : 0L, reverse, pruning, sizeof(long))
    {
        values = new long[numHits];
    }

    public override int Compare(int slot1, int slot2)
    {
        return values[slot1].CompareTo(values[slot2]);
    }

    public override void SetTopValue(long value)
    {
        base.SetTopValue(value);
        topValue = value;
    }

    public override long Value(int slot)
    {
        return values[slot];
    }

    protected override long MissingValueAsComparableLong()
    {
        return missingValue;
    }

    protected override long SortableBytesToLong(byte[] bytes)
    {
        return NumericUtils.SortableBytesToLong(bytes, 0);
    }

    public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        return new LongLeafComparator(context, this, false);
    }

    /// <summary>
    /// Leaf comparator for <see cref="Lucene.Search.Comparators.LongComparator"/> that provides skipping functionality
    /// </summary>
    public class LongLeafComparator : NumericLeafComparator
    {
        public LongLeafComparator(LeafReaderContext context, LongComparator pclass, bool delayInit) : base(context, pclass, true)
        {
            this.pclass = pclass;
            if (!delayInit)
                workaroundInit();
        }

        private long GetValueForDoc(int doc)
        {
            if (docValues.AdvanceExact(doc))
            {
                return docValues.LongValue();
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

        protected internal override long BottomAsComparableLong()
        {
            return this.pclass.bottom;
        }

        protected internal override long TopAsComparableLong()
        {
            return this.pclass.topValue;
        }

        private readonly LongComparator pclass;
    }
}
