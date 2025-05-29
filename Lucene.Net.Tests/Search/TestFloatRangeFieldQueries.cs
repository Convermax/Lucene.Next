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
public class TestFloatRangeFieldQueries : BaseRangeFieldQueryTestCase
{
    private static readonly string FIELD_NAME = "floatRangeField";
    private float NextFloatInternal()
    {
        switch (Random().NextInt(5))
        {
            case 0:
                return Float.NEGATIVE_INFINITY;
            case 1:
                return Float.POSITIVE_INFINITY;
            default:
                if (Random().NextBoolean())
                {
                    return Random().NextFloat();
                }
                else
                {
                    return (Random().NextInt(15) - 7) / 3F;
                }

                break;
        }
    }

    protected override Range NextRange(int dimensions)
    {
        float[] min = new float[dimensions];
        float[] max = new float[dimensions];
        float minV, maxV;
        for (int d = 0; d < dimensions; ++d)
        {
            minV = NextFloatInternal();
            maxV = NextFloatInternal();
            min[d] = Math.Min(minV, maxV);
            max[d] = Math.Max(minV, maxV);
        }

        return new FloatTestRange(min, max);
    }

    protected override FloatRange NewRangeField(Range r)
    {
        return new FloatRange(FIELD_NAME, ((FloatTestRange)(r)).min, ((FloatTestRange)(r)).max);
    }

    protected override Query NewIntersectsQuery(Range r)
    {
        return FloatRange.NewIntersectsQuery(FIELD_NAME, ((FloatTestRange)(r)).min, ((FloatTestRange)(r)).max);
    }

    protected override Query NewContainsQuery(Range r)
    {
        return FloatRange.NewContainsQuery(FIELD_NAME, ((FloatTestRange)(r)).min, ((FloatTestRange)(r)).max);
    }

    protected override Query NewWithinQuery(Range r)
    {
        return FloatRange.NewWithinQuery(FIELD_NAME, ((FloatTestRange)(r)).min, ((FloatTestRange)(r)).max);
    }

    protected override Query NewCrossesQuery(Range r)
    {
        return FloatRange.NewCrossesQuery(FIELD_NAME, ((FloatTestRange)(r)).min, ((FloatTestRange)(r)).max);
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
        document.Add(new FloatRange(FIELD_NAME, new float[] { -10.0F, -10.0F }, new float[] { 9.1F, 10.1F }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new FloatRange(FIELD_NAME, new float[] { 10.0F, -10.0F }, new float[] { 20.0F, 10.0F }));
        writer.AddDocument(document);
        // intersects (contains, crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new FloatRange(FIELD_NAME, new float[] { -20.0F, -20.0F }, new float[] { 30.0F, 30.1F }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new FloatRange(FIELD_NAME, new float[] { -11.1F, -11.2F }, new float[] { 1.23F, 11.5F }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new FloatRange(FIELD_NAME, new float[] { 12.33F, 1.2F }, new float[] { 15.1F, 29.9F }));
        writer.AddDocument(document);
        // disjoint
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new FloatRange(FIELD_NAME, new float[] { -122.33F, 1.2F }, new float[] { -115.1F, 29.9F }));
        writer.AddDocument(document);
        // intersects (crosses)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new FloatRange(FIELD_NAME, new float[] { Float.NEGATIVE_INFINITY, 1.2F }, new float[] { -11.0F, 29.9F }));
        writer.AddDocument(document);
        // equal (within, contains, intersects)
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(new FloatRange(FIELD_NAME, new float[] { -11F, -15F }, new float[] { 15F, 20F }));
        writer.AddDocument(document);
        // search
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        AssertEquals(7, searcher.Count(FloatRange.NewIntersectsQuery(FIELD_NAME, new float[] { -11.0F, -15.0F }, new float[] { 15.0F, 20.0F })));
        AssertEquals(2, searcher.Count(FloatRange.NewWithinQuery(FIELD_NAME, new float[] { -11.0F, -15.0F }, new float[] { 15.0F, 20.0F })));
        AssertEquals(2, searcher.Count(FloatRange.NewContainsQuery(FIELD_NAME, new float[] { -11.0F, -15.0F }, new float[] { 15.0F, 20.0F })));
        AssertEquals(5, searcher.Count(FloatRange.NewCrossesQuery(FIELD_NAME, new float[] { -11.0F, -15.0F }, new float[] { 15.0F, 20.0F })));
        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// FloatRange test class implementation - use to validate FloatRange
    /// </summary>
    private class FloatTestRange : Range
    {
        internal float[] min;
        internal float[] max;
        internal FloatTestRange(float[] min, float[] max)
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

        protected override float GetMin(int dim)
        {
            return min[dim];
        }

        protected override void SetMin(int dim, object val)
        {
            float v = (float)(val);
            if (min[dim] < v)
            {
                max[dim] = v;
            }
            else
            {
                min[dim] = v;
            }
        }

        protected override float GetMax(int dim)
        {
            return max[dim];
        }

        protected override void SetMax(int dim, object val)
        {
            float v = (float)(val);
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
            FloatTestRange o = (FloatTestRange)(other);
            return DummyArrays.Equals(min, o.min) && DummyArrays.Equals(max, o.max);
        }

        protected override bool IsDisjoint(Range o)
        {
            FloatTestRange other = (FloatTestRange)(o);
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
            FloatTestRange other = (FloatTestRange)(o);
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
            FloatTestRange other = (FloatTestRange)(o);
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