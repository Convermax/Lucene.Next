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

    public override int Value(int slot)
    {
        return values[slot];
    }

    protected override long MissingValueAsComparableLong()
    {
        return missingValue;
    }

    protected override long SortableBytesToLong(byte[] bytes)
    {
        return NumericUtils.SortableBytesToInt(bytes, 0);
    }

    public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        return new IntLeafComparator(context, this, false);
    }

    /// <summary>
    /// Leaf comparator for {@link IntComparator} that provides skipping functionality
    /// </summary>
    public class IntLeafComparator : NumericLeafComparator
    {
        public IntLeafComparator(LeafReaderContext context, IntComparator pclass, bool delayInit) : base(context, pclass, true)
        {
            this.pclass = pclass;
            if(!delayInit)
                workaroundInit();
        }

        private int GetValueForDoc(int doc)
        {
            if (docValues.AdvanceExact(doc))
            {
                return (int)(docValues.LongValue());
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

        private readonly IntComparator pclass;
    }
}