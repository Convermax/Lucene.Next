using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
using Org.Apache.Lucene.Tests.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public class TestIntRangeFieldQueries : BaseRangeFieldQueryTestCase
{
    private static readonly string FIELD_NAME = "intRangeField";
    private int NextIntInternal()
    {
        switch (Random().NextInt(5))
        {
            case 0:
                return int.MinValue;
            case 1:
                return int.MaxValue;
            default:
                int bpv = Random().NextInt(32);
                switch (bpv)
                {
                    case 32:
                        return Random().NextInt();
                    default:
                        int v = TestUtil.NextInt(Random(), 0, (1 << bpv) - 1);
                        if (bpv > 0)
                        {
                            // negative values sometimes
                            v -= 1 << (bpv - 1);
                        }

                        return v;
                        break;
                }

                break;
        }
    }

    protected override Range NextRange(int dimensions)
    {
        int[] min = new int[dimensions];
        int[] max = new int[dimensions];
        int minV, maxV;
        for (int d = 0; d < dimensions; ++d)
        {
            minV = NextIntInternal();
            maxV = NextIntInternal();
            min[d] = Math.Min(minV, maxV);
            max[d] = Math.Max(minV, maxV);
        }

        return new IntTestRange(min, max);
    }

    protected override org.apache.lucene.document.IntRange NewRangeField(Range r)
    {
        return new IntRange(FIELD_NAME, ((IntTestRange)(r)).min, ((IntTestRange)(r)).max);
    }

    protected override Query NewIntersectsQuery(Range r)
    {
        return IntRange.NewIntersectsQuery(FIELD_NAME, ((IntTestRange)(r)).min, ((IntTestRange)(r)).max);
    }

    protected override Query NewContainsQuery(Range r)
    {
        return IntRange.NewContainsQuery(FIELD_NAME, ((IntTestRange)(r)).min, ((IntTestRange)(r)).max);
    }

    protected override Query NewWithinQuery(Range r)
    {
        return IntRange.NewWithinQuery(FIELD_NAME, ((IntTestRange)(r)).min, ((IntTestRange)(r)).max);
    }

    protected override Query NewCrossesQuery(Range r)
    {
        return IntRange.NewCrossesQuery(FIELD_NAME, ((IntTestRange)(r)).min, ((IntTestRange)(r)).max);
    }

    /// <summary>
    /// Basic test
    /// </summary>
    public virtual void TestBasics()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir);
        // intersects (within)
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        document.Add(new IntRange(FIELD_NAME, new int[] { -10, -10 }, new int[] { 9, 10 }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new IntRange(FIELD_NAME, new int[] { 10, -10 }, new int[] { 20, 10 }));
        writer.AddDocument(document);
        // intersects (contains / crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new IntRange(FIELD_NAME, new int[] { -20, -20 }, new int[] { 30, 30 }));
        writer.AddDocument(document);
        // intersects (within)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new IntRange(FIELD_NAME, new int[] { -11, -11 }, new int[] { 1, 11 }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new IntRange(FIELD_NAME, new int[] { 12, 1 }, new int[] { 15, 29 }));
        writer.AddDocument(document);
        // disjoint
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new IntRange(FIELD_NAME, new int[] { -122, 1 }, new int[] { -115, 29 }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new IntRange(FIELD_NAME, new int[] { int.MinValue, 1 }, new int[] { -11, 29 }));
        writer.AddDocument(document);
        // equal (within, contains, intersects)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new IntRange(FIELD_NAME, new int[] { -11, -15 }, new int[] { 15, 20 }));
        writer.AddDocument(document);
        // search
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(7, searcher.Count(IntRange.NewIntersectsQuery(FIELD_NAME, new int[] { -11, -15 }, new int[] { 15, 20 })));
        AssertEquals(3, searcher.Count(IntRange.NewWithinQuery(FIELD_NAME, new int[] { -11, -15 }, new int[] { 15, 20 })));
        AssertEquals(2, searcher.Count(IntRange.NewContainsQuery(FIELD_NAME, new int[] { -11, -15 }, new int[] { 15, 20 })));
        AssertEquals(4, searcher.Count(IntRange.NewCrossesQuery(FIELD_NAME, new int[] { -11, -15 }, new int[] { 15, 20 })));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// IntRange test class implementation - use to validate IntRange
    /// </summary>
    protected class IntTestRange : Range
    {
        internal int[] min;
        internal int[] max;
        internal IntTestRange(int[] min, int[] max)
        {
            if (!(min != null && max != null && min.Length > 0 && max.Length > 0))
                throw new InvalidOperationException("test box: min/max cannot be null or empty");
            if (!(min.Length == max.Length))
                throw new InvalidOperationException("test box: min/max length do not agree");
            this.min = min;
            this.max = max;
        }

        protected override int NumDimensions()
        {
            return min.Length;
        }

        protected override int GetMin(int dim)
        {
            return min[dim];
        }

        protected override void SetMin(int dim, object val)
        {
            int v = (int)(val);
            if (min[dim] < v)
            {
                max[dim] = v;
            }
            else
            {
                min[dim] = v;
            }
        }

        protected override int GetMax(int dim)
        {
            return max[dim];
        }

        protected override void SetMax(int dim, object val)
        {
            int v = (int)(val);
            if (max[dim] > v)
            {
                min[dim] = v;
            }
            else
            {
                max[dim] = v;
            }
        }

        protected override bool IsEqual(Range other)
        {
            IntTestRange o = (IntTestRange)(other);
            return DummyArrays.Equals(min, o.min) && DummyArrays.Equals(max, o.max);
        }

        protected override bool IsDisjoint(Range o)
        {
            IntTestRange other = (IntTestRange)(o);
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
            IntTestRange other = (IntTestRange)(o);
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
            IntTestRange other = (IntTestRange)(o);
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