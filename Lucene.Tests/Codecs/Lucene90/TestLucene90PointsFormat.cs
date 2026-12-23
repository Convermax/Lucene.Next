using Lucene.Codecs;
using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.PointValues;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util.Bkd;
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

namespace Lucene.Codecs.Lucene90;
public class TestLucene90PointsFormat : BasePointsFormatTestCase
{
    private Codec codec;
    private int maxPointsInLeafNode;
    public override void SetUp()
    {
        base.SetUp();
        // standard issue
        Codec defaultCodec = TestUtil.GetDefaultCodec();
        if (Random().NextBoolean())
        {
            // randomize parameters
            maxPointsInLeafNode = TestUtil.NextInt(Random(), 50, 500);
            double maxMBSortInHeap = 3.0 + (3 * Random().NextDouble());
            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: using Lucene60PointsFormat with maxPointsInLeafNode=" + maxPointsInLeafNode + " and maxMBSortInHeap=" + maxMBSortInHeap);
            }

            // sneaky impersonation!
            codec = new AnonymousFilterCodec(this, defaultCodec.GetName(), defaultCodec, maxMBSortInHeap);
        }
        else
        {
            // standard issue
            codec = defaultCodec;
            maxPointsInLeafNode = BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE;
        }
    }

    private sealed class AnonymousPointsFormat : PointsFormat
    {
        public override PointsWriter FieldsWriter(SegmentWriteState writeState)
        {
            return new Lucene90PointsWriter(writeState, this.pclass.maxPointsInLeafNode, maxMBSortInHeap);
        }

        public override PointsReader FieldsReader(SegmentReadState readState)
        {
            return new Lucene90PointsReader(readState);
        }
        

        private readonly TestLucene90PointsFormat pclass;
        private readonly double maxMBSortInHeap;

        public AnonymousPointsFormat(TestLucene90PointsFormat pclass, double maxMBSortInHeap)
        {
            this.pclass = pclass;
            this.maxMBSortInHeap = maxMBSortInHeap;
        }
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        private readonly double maxMBSortInHeap;
        private readonly TestLucene90PointsFormat pclass;
        public AnonymousFilterCodec(TestLucene90PointsFormat pclass, string name, Codec @delegate, double maxMBSortInHeap) : base(name, @delegate)
        {
            this.pclass = pclass;
            this.maxMBSortInHeap = maxMBSortInHeap;
        }

        public override PointsFormat PointsFormat()
        {
            return new AnonymousPointsFormat(pclass, maxMBSortInHeap);
        }
    }

    protected override Codec GetCodec()
    {
        return codec;
    }

    public override void TestMergeStability()
    {
        AssumeFalse("TODO: mess with the parameters and test gets angry!", codec is FilterCodec);
        base.TestMergeStability();
    }

    // TODO: clean up the math/estimation here rather than suppress so many warnings
    public virtual void TestEstimatePointCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Avoid mockRandomMP since it may cause non-optimal merges that make the
        // number of points per leaf hard to predict
        while (iwc.GetMergePolicy() is MockRandomMergePolicy)
        {
            iwc.SetMergePolicy(NewMergePolicy());
        }

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        byte[] pointValue = new byte[3];
        byte[] uniquePointValue = new byte[3];
        Random().NextBytes(uniquePointValue);
        int numDocs = TEST_NIGHTLY ? AtLeast(10000) : AtLeast(500); // at night, make sure we have several leaves
        bool multiValues = Random().NextBoolean();
        int totalValues = 0;
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (i == numDocs / 2)
            {
                totalValues++;
                doc.Add(new BinaryPoint("f", uniquePointValue));
            }
            else
            {
                int numValues = (multiValues) ? TestUtil.NextInt(Random(), 2, 100) : 1;
                for (int j = 0; j < numValues; j++)
                {
                    do
                    {
                        Random().NextBytes(pointValue);
                    }
                    while (DummyArrays.Equals(pointValue, uniquePointValue));
                    doc.Add(new BinaryPoint("f", pointValue));
                    totalValues++;
                }
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader lr = GetOnlyLeafReader(r);
        PointValues points = lr.GetPointValues("f");
        Lucene.Index.PointValues.IntersectVisitor allPointsVisitor = new AnonymousLuceneIndexPointValuesIntersectVisitor();
        AssertEquals(totalValues, points.EstimatePointCount(allPointsVisitor));
        AssertEquals(numDocs, points.EstimateDocCount(allPointsVisitor));
        Lucene.Index.PointValues.IntersectVisitor noPointsVisitor = new AnonymousLuceneIndexPointValuesIntersectVisitor1();
        // Return 0 if no points match
        AssertEquals(0, points.EstimatePointCount(noPointsVisitor));
        AssertEquals(0, points.EstimateDocCount(noPointsVisitor));
        Lucene.Index.PointValues.IntersectVisitor onePointMatchVisitor = new AnonymousLuceneIndexPointValuesIntersectVisitor2(uniquePointValue);
        // If only one point matches, then the point count is (maxPointsInLeafNode + 1) / 2
        // in general, or maybe 2x that if the point is a split value
        long pointCount = points.EstimatePointCount(onePointMatchVisitor);
        long lastNodePointCount = totalValues % maxPointsInLeafNode;
        AssertTrue("" + pointCount, pointCount == (maxPointsInLeafNode + 1) / 2 || pointCount == (lastNodePointCount + 1) / 2 || pointCount == 2 * ((maxPointsInLeafNode + 1) / 2) || pointCount == ((maxPointsInLeafNode + 1) / 2) + ((lastNodePointCount + 1) / 2)); // if the point is a split value and one leaf is not fully populated
        long docCount = points.EstimateDocCount(onePointMatchVisitor);
        if (multiValues)
        {
            AssertEquals(docCount, (long)((docCount * (1D - Math.Pow((numDocs - pointCount) / points.Size(), points.Size() / docCount)))));
        }
        else
        {
            AssertEquals(Math.Min(pointCount, numDocs), docCount);
        }

        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override void Visit(int docID)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_INSIDE_QUERY;
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor1 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override void Visit(int docID)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_OUTSIDE_QUERY;
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor2 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override void Visit(int docID)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            if (DummyArrays.CompareUnsigned(uniquePointValue, 0, 3, maxPackedValue, 0, 3) > 0 || DummyArrays.CompareUnsigned(uniquePointValue, 0, 3, minPackedValue, 0, 3) < 0)
            {
                return Relation.CELL_OUTSIDE_QUERY;
            }

            return Relation.CELL_CROSSES_QUERY;
        }

        private readonly byte[] uniquePointValue;
        public AnonymousLuceneIndexPointValuesIntersectVisitor2(byte[] uniquePointValue)
        {
            this.uniquePointValue = uniquePointValue;
        }
    }

    // The tree is always balanced in the N dims case, and leaves are
    // not all full so things are a bit different
    // TODO: clean up the math/estimation here rather than suppress so many warnings
    public virtual void TestEstimatePointCount2Dims()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        byte[][] pointValue = new byte[2][];
        pointValue[0] = new byte[3];
        pointValue[1] = new byte[3];
        byte[][] uniquePointValue = new byte[2][];
        uniquePointValue[0] = new byte[3];
        uniquePointValue[1] = new byte[3];
        Random().NextBytes(uniquePointValue[0]);
        Random().NextBytes(uniquePointValue[1]);
        int numDocs = TEST_NIGHTLY ? AtLeast(10000) : AtLeast(1000); // in nightly, make sure we have several leaves
        bool multiValues = Random().NextBoolean();
        int totalValues = 0;
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            if (i == numDocs / 2)
            {
                doc.Add(new BinaryPoint("f", uniquePointValue));
                totalValues++;
            }
            else
            {
                int numValues = (multiValues) ? TestUtil.NextInt(Random(), 2, 100) : 1;
                for (int j = 0; j < numValues; j++)
                {
                    do
                    {
                        Random().NextBytes(pointValue[0]);
                        Random().NextBytes(pointValue[1]);
                    }
                    while (DummyArrays.Equals(pointValue[0], uniquePointValue[0]) || DummyArrays.Equals(pointValue[1], uniquePointValue[1]));
                    doc.Add(new BinaryPoint("f", pointValue));
                    totalValues++;
                }
            }

            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader r = DirectoryReader.Open(w);
        w.Dispose();
        LeafReader lr = GetOnlyLeafReader(r);
        PointValues points = lr.GetPointValues("f");
        Lucene.Index.PointValues.IntersectVisitor allPointsVisitor = new AnonymousLuceneIndexPointValuesIntersectVisitor3();
        AssertEquals(totalValues, points.EstimatePointCount(allPointsVisitor));
        AssertEquals(numDocs, points.EstimateDocCount(allPointsVisitor));
        Lucene.Index.PointValues.IntersectVisitor noPointsVisitor = new AnonymousLuceneIndexPointValuesIntersectVisitor4();
        // Return 0 if no points match
        AssertEquals(0, points.EstimatePointCount(noPointsVisitor));
        AssertEquals(0, points.EstimateDocCount(noPointsVisitor));
        Lucene.Index.PointValues.IntersectVisitor onePointMatchVisitor = new AnonymousLuceneIndexPointValuesIntersectVisitor5(uniquePointValue);
        long pointCount = points.EstimatePointCount(onePointMatchVisitor);
        long lastNodePointCount = totalValues % maxPointsInLeafNode;
        AssertTrue("" + pointCount, pointCount == (maxPointsInLeafNode + 1) / 2 || pointCount == (lastNodePointCount + 1) / 2 || pointCount == 2 * ((maxPointsInLeafNode + 1) / 2) || pointCount == ((maxPointsInLeafNode + 1) / 2) + ((lastNodePointCount + 1) / 2) || pointCount == 4 * ((maxPointsInLeafNode + 1) / 2) || pointCount == 3 * ((maxPointsInLeafNode + 1) / 2) + ((lastNodePointCount + 1) / 2));
        long docCount = points.EstimateDocCount(onePointMatchVisitor);
        if (multiValues)
        {
            AssertEquals(docCount, (long)((docCount * (1D - Math.Pow((numDocs - pointCount) / points.Size(), points.Size() / docCount)))));
        }
        else
        {
            AssertEquals(Math.Min(pointCount, numDocs), docCount);
        }

        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor3 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override void Visit(int docID)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_INSIDE_QUERY;
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor4 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override void Visit(int docID)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_OUTSIDE_QUERY;
        }
    }

    private sealed class AnonymousLuceneIndexPointValuesIntersectVisitor5 : Lucene.Index.PointValues.IntersectVisitor
    {
        public override void Visit(int docID, byte[] packedValue)
        {
        }

        public override void Visit(int docID)
        {
        }

        public override Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            for (int dim = 0; dim < 2; ++dim)
            {
                if (DummyArrays.CompareUnsigned(uniquePointValue[dim], 0, 3, maxPackedValue, dim * 3, dim * 3 + 3) > 0 || DummyArrays.CompareUnsigned(uniquePointValue[dim], 0, 3, minPackedValue, dim * 3, dim * 3 + 3) < 0)
                {
                    return Relation.CELL_OUTSIDE_QUERY;
                }
            }

            return Relation.CELL_CROSSES_QUERY;
        }

        private readonly byte[][] uniquePointValue;
        public AnonymousLuceneIndexPointValuesIntersectVisitor5(byte[][] uniquePointValue)
        {
            this.uniquePointValue = uniquePointValue;
        }
    }
}
