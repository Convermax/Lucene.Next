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

    public override double Value(int slot)
    {
        return values[slot];
    }

    protected override long MissingValueAsComparableLong()
    {
        return NumericUtils.DoubleToSortableLong(missingValue);
    }

    protected override long SortableBytesToLong(byte[] bytes)
    {
        return NumericUtils.SortableBytesToLong(bytes, 0);
    }

    public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        return new DoubleLeafComparator(context, this, false);
    }

    /// <summary>
    /// Leaf comparator for {@link DoubleComparator} that provides skipping functionality
    /// </summary>
    public class DoubleLeafComparator : NumericLeafComparator
    {
        public DoubleLeafComparator(LeafReaderContext context, DoubleComparator pclass, bool delayInit) : base(context, pclass, true)
        {
            this.pclass = pclass;
            if(!delayInit)
                workaroundInit();
        }

        private double GetValueForDoc(int doc)
        {
            if (docValues.AdvanceExact(doc))
            {
                return BitConverter.Int64BitsToDouble(docValues.LongValue());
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

        public override long BottomAsComparableLong()
        {
            return NumericUtils.DoubleToSortableLong(this.pclass.bottom);
        }

        public override long TopAsComparableLong()
        {
            return NumericUtils.DoubleToSortableLong(this.pclass.topValue);
        }

        private readonly DoubleComparator pclass;
    }
}