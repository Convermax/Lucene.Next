using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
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

namespace Lucene.Search;
public class TestLongRangeFieldQueries : BaseRangeFieldQueryTestCase
{
    private static readonly string FIELD_NAME = "longRangeField";
    private long NextLongInternal()
    {
        switch (Random().NextInt(5))
        {
            case 0:
                return long.MinValue;
            case 1:
                return long.MaxValue;
            default:
                int bpv = Random().NextInt(64);
                switch (bpv)
                {
                    case 64:
                        return Random().NextLong();
                    default:
                        long v = TestUtil.NextLong(Random(), 0, (1L << bpv) - 1);
                        if (bpv > 0)
                        {
                            // negative values sometimes
                            v -= 1L << (bpv - 1);
                        }

                        return v;
                        break;
                }

                break;
        }
    }

    protected override Range NextRange(int dimensions)
    {
        long[] min = new long[dimensions];
        long[] max = new long[dimensions];
        long minV, maxV;
        for (int d = 0; d < dimensions; ++d)
        {
            minV = NextLongInternal();
            maxV = NextLongInternal();
            min[d] = Math.Min(minV, maxV);
            max[d] = Math.Max(minV, maxV);
        }

        return new LongTestRange(min, max);
    }

    protected override LongRange NewRangeField(Range r)
    {
        return new LongRange(FIELD_NAME, ((LongTestRange)(r)).min, ((LongTestRange)(r)).max);
    }

    protected override Query NewIntersectsQuery(Range r)
    {
        return LongRange.NewIntersectsQuery(FIELD_NAME, ((LongTestRange)(r)).min, ((LongTestRange)(r)).max);
    }

    protected override Query NewContainsQuery(Range r)
    {
        return LongRange.NewContainsQuery(FIELD_NAME, ((LongTestRange)(r)).min, ((LongTestRange)(r)).max);
    }

    protected override Query NewWithinQuery(Range r)
    {
        return LongRange.NewWithinQuery(FIELD_NAME, ((LongTestRange)(r)).min, ((LongTestRange)(r)).max);
    }

    protected override Query NewCrossesQuery(Range r)
    {
        return LongRange.NewCrossesQuery(FIELD_NAME, ((LongTestRange)(r)).min, ((LongTestRange)(r)).max);
    }

    /// <summary>
    /// Basic test
    /// </summary>
    public virtual void TestBasics()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // intersects (within)
        Lucene.Document.Document document = new Lucene.Document.Document();
        document.Add(new LongRange(FIELD_NAME, new long[] { -10, -10 }, new long[] { 9, 10 }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Lucene.Document.Document();
        document.Add(new LongRange(FIELD_NAME, new long[] { 10, -10 }, new long[] { 20, 10 }));
        writer.AddDocument(document);
        // intersects (contains, crosses)
        document = new Lucene.Document.Document();
        document.Add(new LongRange(FIELD_NAME, new long[] { -20, -20 }, new long[] { 30, 30 }));
        writer.AddDocument(document);
        // intersects (within)
        document = new Lucene.Document.Document();
        document.Add(new LongRange(FIELD_NAME, new long[] { -11, -11 }, new long[] { 1, 11 }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Lucene.Document.Document();
        document.Add(new LongRange(FIELD_NAME, new long[] { 12, 1 }, new long[] { 15, 29 }));
        writer.AddDocument(document);
        // disjoint
        document = new Lucene.Document.Document();
        document.Add(new LongRange(FIELD_NAME, new long[] { -122, 1 }, new long[] { -115, 29 }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Lucene.Document.Document();
        document.Add(new LongRange(FIELD_NAME, new long[] { long.MinValue, 1 }, new long[] { -11, 29 }));
        writer.AddDocument(document);
        // equal (within, contains, intersects)
        document = new Lucene.Document.Document();
        document.Add(new LongRange(FIELD_NAME, new long[] { -11, -15 }, new long[] { 15, 20 }));
        writer.AddDocument(document);
        // search
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(7, searcher.Count(LongRange.NewIntersectsQuery(FIELD_NAME, new long[] { -11, -15 }, new long[] { 15, 20 })));
        AssertEquals(3, searcher.Count(LongRange.NewWithinQuery(FIELD_NAME, new long[] { -11, -15 }, new long[] { 15, 20 })));
        AssertEquals(2, searcher.Count(LongRange.NewContainsQuery(FIELD_NAME, new long[] { -11, -15 }, new long[] { 15, 20 })));
        AssertEquals(4, searcher.Count(LongRange.NewCrossesQuery(FIELD_NAME, new long[] { -11, -15 }, new long[] { 15, 20 })));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// LongRange test class implementation - use to validate LongRange
    /// </summary>
    private class LongTestRange : Range
    {
        internal long[] min;
        internal long[] max;
        internal LongTestRange(long[] min, long[] max)
        {
            if (Asserts.Enabled && !(min != null && max != null && min.Length > 0 && max.Length > 0))
                throw new InvalidOperationException("test box: min/max cannot be null or empty");
            if (Asserts.Enabled && !(min.Length == max.Length))
                throw new InvalidOperationException("test box: min/max length do not agree");
            this.min = min;
            this.max = max;
        }

        public override int NumDimensions()
        {
            return min.Length;
        }

        public override object GetMin(int dim)
        {
            return min[dim];
        }

        public override void SetMin(int dim, object val)
        {
            long v = (long)(val);
            if (min[dim] < v)
            {
                max[dim] = v;
            }
            else
            {
                min[dim] = v;
            }
        }

        public override object GetMax(int dim)
        {
            return max[dim];
        }

        public override void SetMax(int dim, object val)
        {
            long v = (long)(val);
            if (max[dim] > v)
            {
                min[dim] = v;
            }
            else
            {
                max[dim] = v;
            }
        }

        public override bool IsEqual(Range other)
        {
            LongTestRange o = (LongTestRange)(other);
            return DummyArrays.Equals(min, o.min) && DummyArrays.Equals(max, o.max);
        }

        protected override bool IsDisjoint(Range o)
        {
            LongTestRange other = (LongTestRange)(o);
            for (int d = 0; d < this.min.Length; ++d)
            {
                if (this.min[d] > other.max[d] || this.max[d] < other.min[d])
                {
                    // disjoint:
                    return true;
                }
            }

            return false;
        }

        protected override bool IsWithin(Range o)
        {
            LongTestRange other = (LongTestRange)(o);
            for (int d = 0; d < this.min.Length; ++d)
            {
                if ((this.min[d] >= other.min[d] && this.max[d] <= other.max[d]) == false)
                {
                    // not within:
                    return false;
                }
            }

            return true;
        }

        protected override bool Contains(Range o)
        {
            LongTestRange other = (LongTestRange)(o);
            for (int d = 0; d < this.min.Length; ++d)
            {
                if ((this.min[d] <= other.min[d] && this.max[d] >= other.max[d]) == false)
                {
                    // not contains:
                    return false;
                }
            }

            return true;
        }

        public override string ToString()
        {
            StringBuilder b = new StringBuilder();
            b.Append("Box(");
            b.Append(min[0]);
            b.Append(" TO ");
            b.Append(max[0]);
            for (int d = 1; d < min.Length; ++d)
            {
                b.Append(", ");
                b.Append(min[d]);
                b.Append(" TO ");
                b.Append(max[d]);
            }

            b.Append(")");
            return b.ToString();
        }
    }
}