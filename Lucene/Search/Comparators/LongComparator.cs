using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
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

namespace Lucene.Search.Comparators;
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

    public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        return new LongLeafComparator(context, this, false);
    }

    /// <summary>
    /// Leaf comparator for {@link LongComparator} that provides skipping functionality
    /// </summary>
    public class LongLeafComparator : NumericLeafComparator
    {
        public LongLeafComparator(LeafReaderContext context, LongComparator pclass, bool delayInit) : base(context, pclass, true)
        {
            this.pclass = pclass;
            if(!delayInit)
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

        public override long BottomAsComparableLong()
        {
            return this.pclass.bottom;
        }

        public override long TopAsComparableLong()
        {
            return this.pclass.topValue;
        }

        private readonly LongComparator pclass;
    }
}