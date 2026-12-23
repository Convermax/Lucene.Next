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

    public override float Value(int slot)
    {
        return values[slot];
    }

    protected override long MissingValueAsComparableLong()
    {
        return NumericUtils.FloatToSortableInt(missingValue);
    }

    protected override long SortableBytesToLong(byte[] bytes)
    {
        return NumericUtils.SortableBytesToInt(bytes, 0);
    }

    public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        return new FloatLeafComparator(context, this, false);
    }

    /// <summary>
    /// Leaf comparator for {@link FloatComparator} that provides skipping functionality
    /// </summary>
    public class FloatLeafComparator : NumericLeafComparator
    {
        public FloatLeafComparator(LeafReaderContext context, FloatComparator pclass, bool delayInit) : base(context, pclass, true)
        {
            this.pclass = pclass;
            if(!delayInit)
                workaroundInit();
        }

        private float GetValueForDoc(int doc)
        {
            if (docValues.AdvanceExact(doc))
            {
                return FloatUtils.IntBitsToFloat((int)(docValues.LongValue()));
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

        public override long BottomAsComparableLong()
        {
            return NumericUtils.FloatToSortableInt(this.pclass.bottom);
        }

        public override long TopAsComparableLong()
        {
            return NumericUtils.FloatToSortableInt(this.pclass.topValue);
        }

        private readonly FloatComparator pclass;
    }
}