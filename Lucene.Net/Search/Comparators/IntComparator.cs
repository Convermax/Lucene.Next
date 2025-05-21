using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search.Comparators;
public class IntComparator : NumericComparator<int>
{
    private readonly int[] values;
    protected int topValue;
    protected int bottom;
    public IntComparator(int numHits, string field, int missingValue, bool reverse, Pruning pruning) : base(field, missingValue != null ? missingValue : 0, reverse, pruning, sizeof(int))
    {
        values = new int[numHits];
    }

    public override int Compare(int slot1, int slot2)
    {
        return Integer.Compare(values[slot1], values[slot2]);
    }

    public override void SetTopValue(int value)
    {
        base.SetTopValue(value);
        topValue = value;
    }

    public override int Value(int slot)
    {
        return Integer.ValueOf(values[slot]);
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
        return new IntLeafComparator(context);
    }

    /// <summary>
    /// Leaf comparator for {@link IntComparator} that provides skipping functionality
    /// </summary>
    public class IntLeafComparator : NumericLeafComparator
    {
        public IntLeafComparator(LeafReaderContext context) : base(context)
        {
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
            return Integer.Compare(this.pclass.bottom, GetValueForDoc(doc));
        }

        public override int CompareTop(int doc)
        {
            return Integer.Compare(this.pclass.topValue, GetValueForDoc(doc));
        }

        public override void Copy(int slot, int doc)
        {
            this.pclass.values[slot] = GetValueForDoc(doc);
            base.Copy(slot, doc);
        }

        protected override long BottomAsComparableLong()
        {
            return this.pclass.bottom;
        }

        protected override long TopAsComparableLong()
        {
            return this.pclass.topValue;
        }

        private readonly IntComparator pclass;
    }
}