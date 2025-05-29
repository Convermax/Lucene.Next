using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Search;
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

namespace Org.Apache.Lucene.Search;
public class TestDoubleRangeFieldQueries : BaseRangeFieldQueryTestCase
{
    private static readonly string FIELD_NAME = "doubleRangeField";
    private double NextDoubleInternal()
    {
        switch (Random().NextInt(5))
        {
            case 0:
                return Double.NEGATIVE_INFINITY;
            case 1:
                return Double.POSITIVE_INFINITY;
            default:
                if (Random().NextBoolean())
                {
                    return Random().NextDouble();
                }
                else
                {
                    return (Random().NextInt(15) - 7) / 3D;
                }

                break;
        }
    }

    protected override Range NextRange(int dimensions)
    {
        double[] min = new double[dimensions];
        double[] max = new double[dimensions];
        double minV, maxV;
        for (int d = 0; d < dimensions; ++d)
        {
            minV = NextDoubleInternal();
            maxV = NextDoubleInternal();
            min[d] = Math.Min(minV, maxV);
            max[d] = Math.Max(minV, maxV);
        }

        return new DoubleTestRange(min, max);
    }

    protected override DoubleRange NewRangeField(Range r)
    {
        return new DoubleRange(FIELD_NAME, ((DoubleTestRange)(r)).min, ((DoubleTestRange)(r)).max);
    }

    protected override Query NewIntersectsQuery(Range r)
    {
        return DoubleRange.NewIntersectsQuery(FIELD_NAME, ((DoubleTestRange)(r)).min, ((DoubleTestRange)(r)).max);
    }

    protected override Query NewContainsQuery(Range r)
    {
        return DoubleRange.NewContainsQuery(FIELD_NAME, ((DoubleTestRange)(r)).min, ((DoubleTestRange)(r)).max);
    }

    protected override Query NewWithinQuery(Range r)
    {
        return DoubleRange.NewWithinQuery(FIELD_NAME, ((DoubleTestRange)(r)).min, ((DoubleTestRange)(r)).max);
    }

    protected override Query NewCrossesQuery(Range r)
    {
        return DoubleRange.NewCrossesQuery(FIELD_NAME, ((DoubleTestRange)(r)).min, ((DoubleTestRange)(r)).max);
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
        document.Add(new DoubleRange(FIELD_NAME, new double[] { -10.0, -10.0 }, new double[] { 9.1, 10.1 }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new DoubleRange(FIELD_NAME, new double[] { 10.0, -10.0 }, new double[] { 20.0, 10.0 }));
        writer.AddDocument(document);
        // intersects (contains, crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new DoubleRange(FIELD_NAME, new double[] { -20.0, -20.0 }, new double[] { 30.0, 30.1 }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new DoubleRange(FIELD_NAME, new double[] { -11.1, -11.2 }, new double[] { 1.23, 11.5 }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new DoubleRange(FIELD_NAME, new double[] { 12.33, 1.2 }, new double[] { 15.1, 29.9 }));
        writer.AddDocument(document);
        // disjoint
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new DoubleRange(FIELD_NAME, new double[] { -122.33, 1.2 }, new double[] { -115.1, 29.9 }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new DoubleRange(FIELD_NAME, new double[] { Double.NEGATIVE_INFINITY, 1.2 }, new double[] { -11.0, 29.9 }));
        writer.AddDocument(document);
        // equal (within, contains, intersects)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new DoubleRange(FIELD_NAME, new double[] { -11, -15 }, new double[] { 15, 20 }));
        writer.AddDocument(document);
        // search
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(7, searcher.Count(DoubleRange.NewIntersectsQuery(FIELD_NAME, new double[] { -11.0, -15.0 }, new double[] { 15.0, 20.0 })));
        AssertEquals(2, searcher.Count(DoubleRange.NewWithinQuery(FIELD_NAME, new double[] { -11.0, -15.0 }, new double[] { 15.0, 20.0 })));
        AssertEquals(2, searcher.Count(DoubleRange.NewContainsQuery(FIELD_NAME, new double[] { -11.0, -15.0 }, new double[] { 15.0, 20.0 })));
        AssertEquals(5, searcher.Count(DoubleRange.NewCrossesQuery(FIELD_NAME, new double[] { -11.0, -15.0 }, new double[] { 15.0, 20.0 })));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// DoubleRange test class implementation - use to validate DoubleRange
    /// </summary>
    private class DoubleTestRange : Range
    {
        internal double[] min;
        internal double[] max;
        internal DoubleTestRange(double[] min, double[] max)
        {
            if (!(min != null && max != null && min.Length > 0 && max.Length > 0))
                Debug.Fail("test box: min/max cannot be null or empty");
            if (!(min.Length == max.Length))
                Debug.Fail("test box: min/max length do not agree");
            this.min = min;
            this.max = max;
        }

        protected override int NumDimensions()
        {
            return min.Length;
        }

        protected override double GetMin(int dim)
        {
            return min[dim];
        }

        protected override void SetMin(int dim, object val)
        {
            double v = (double)(val);
            if (min[dim] < v)
            {
                max[dim] = v;
            }
            else
            {
                min[dim] = v;
            }
        }

        protected override double GetMax(int dim)
        {
            return max[dim];
        }

        protected override void SetMax(int dim, object val)
        {
            double v = (double)(val);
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
            DoubleTestRange o = (DoubleTestRange)(other);
            return DummyArrays.Equals(min, o.min) && DummyArrays.Equals(max, o.max);
        }

        protected override bool IsDisjoint(Range o)
        {
            DoubleTestRange other = (DoubleTestRange)(o);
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
            DoubleTestRange other = (DoubleTestRange)(o);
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
            DoubleTestRange other = (DoubleTestRange)(o);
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