using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util.Bkd;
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

namespace Org.Apache.Lucene.Codecs.Lucene90;
public class TestLucene90PointsFormat : BasePointsFormatTestCase
{
    private readonly Codec codec;
    private readonly int maxPointsInLeafNode;
    public TestLucene90PointsFormat()
    {
        // standard issue
        Codec defaultCodec = TestUtil.GetDefaultCodec();
        if (Random().NextBoolean())
        {
            // randomize parameters
            maxPointsInLeafNode = TestUtil.NextInt(Random(), 50, 500);
            double maxMBSortInHeap = 3.0 + (3 * Random().NextDouble());
            if (VERBOSE)
            {
                System.@out.Println("TEST: using Lucene60PointsFormat with maxPointsInLeafNode=" + maxPointsInLeafNode + " and maxMBSortInHeap=" + maxMBSortInHeap);
            }

            // sneaky impersonation!
            codec = new AnonymousFilterCodec(defaultCodec.GetName(), defaultCodec);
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

        private readonly AnonymousFilterCodec pclass;
        public AnonymousPointsFormat(AnonymousFilterCodec pclass)
        {
            this.pclass = pclass;
        }
    }

    private sealed class AnonymousFilterCodec : FilterCodec
    {
        public override PointsFormat PointsFormat()
        {
            return new AnonymousPointsFormat(this);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // Avoid mockRandomMP since it may cause non-optimal merges that make the
        // number of points per leaf hard to predict
        while (iwc.GetMergePolicy() is MockRandomMergePolicy)
        {
            iwc.SetMergePolicy(NewMergePolicy());
        }

        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        byte[] pointValue = new byte[3];
        byte[] uniquePointValue = new byte[3];
        Random().NextBytes(uniquePointValue);
        int numDocs = TEST_NIGHTLY ? AtLeast(10000) : AtLeast(500); // at night, make sure we have several leaves
        bool multiValues = Random().NextBoolean();
        int totalValues = 0;
        for (int i = 0; i < numDocs; ++i)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
                    while (Arrays.Equals(pointValue, uniquePointValue));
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
        Org.Apache.Lucene.Index.PointValues.IntersectVisitor allPointsVisitor = new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor();
        AssertEquals(totalValues, points.EstimatePointCount(allPointsVisitor));
        AssertEquals(numDocs, points.EstimateDocCount(allPointsVisitor));
        Org.Apache.Lucene.Index.PointValues.IntersectVisitor noPointsVisitor = new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor1();
        // Return 0 if no points match
        AssertEquals(0, points.EstimatePointCount(noPointsVisitor));
        AssertEquals(0, points.EstimateDocCount(noPointsVisitor));
        Org.Apache.Lucene.Index.PointValues.IntersectVisitor onePointMatchVisitor = new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor2(uniquePointValue);
        // If only one point matches, then the point count is (maxPointsInLeafNode + 1) / 2
        // in general, or maybe 2x that if the point is a split value
        long pointCount = points.EstimatePointCount(onePointMatchVisitor);
        long lastNodePointCount = totalValues % maxPointsInLeafNode;
        AssertTrue("" + pointCount, pointCount == (maxPointsInLeafNode + 1) / 2 || pointCount == (lastNodePointCount + 1) / 2 || pointCount == 2 * ((maxPointsInLeafNode + 1) / 2) || pointCount == ((maxPointsInLeafNode + 1) / 2) + ((lastNodePointCount + 1) / 2)); // if the point is a split value and one leaf is not fully populated
        long docCount = points.EstimateDocCount(onePointMatchVisitor);
        if (multiValues)
        {
            AssertEquals(docCount, (long)((docCount * (1D - Math.Pow((numDocs - pointCount) / points.Count()(), points.Count()() / docCount)))));
        }
        else
        {
            AssertEquals(Math.Min(pointCount, numDocs), docCount);
        }

        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public void Visit(int docID, byte[] packedValue)
        {
        }

        public void Visit(int docID)
        {
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_INSIDE_QUERY;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor1 : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public void Visit(int docID, byte[] packedValue)
        {
        }

        public void Visit(int docID)
        {
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_OUTSIDE_QUERY;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor2 : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public void Visit(int docID, byte[] packedValue)
        {
        }

        public void Visit(int docID)
        {
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            if (Arrays.CompareUnsigned(uniquePointValue, 0, 3, maxPackedValue, 0, 3) > 0 || DummyArrays.CompareUnsigned(uniquePointValue, 0, 3, minPackedValue, 0, 3) < 0)
            {
                return Relation.CELL_OUTSIDE_QUERY;
            }

            return Relation.CELL_CROSSES_QUERY;
        }

        private readonly byte[] uniquePointValue;
        public AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor2(byte[] uniquePointValue)
        {
            this.uniquePointValue = uniquePointValue;
        }
    }

    // The tree is always balanced in the N dims case, and leaves are
    // not all full so things are a bit different
    // TODO: clean up the math/estimation here rather than suppress so many warnings
    public virtual void TestEstimatePointCount2Dims()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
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
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
                    while (Arrays.Equals(pointValue[0], uniquePointValue[0]) || DummyArrays.Equals(pointValue[1], uniquePointValue[1]));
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
        Org.Apache.Lucene.Index.PointValues.IntersectVisitor allPointsVisitor = new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor3();
        AssertEquals(totalValues, points.EstimatePointCount(allPointsVisitor));
        AssertEquals(numDocs, points.EstimateDocCount(allPointsVisitor));
        Org.Apache.Lucene.Index.PointValues.IntersectVisitor noPointsVisitor = new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor4();
        // Return 0 if no points match
        AssertEquals(0, points.EstimatePointCount(noPointsVisitor));
        AssertEquals(0, points.EstimateDocCount(noPointsVisitor));
        Org.Apache.Lucene.Index.PointValues.IntersectVisitor onePointMatchVisitor = new AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor5(uniquePointValue);
        long pointCount = points.EstimatePointCount(onePointMatchVisitor);
        long lastNodePointCount = totalValues % maxPointsInLeafNode;
        AssertTrue("" + pointCount, pointCount == (maxPointsInLeafNode + 1) / 2 || pointCount == (lastNodePointCount + 1) / 2 || pointCount == 2 * ((maxPointsInLeafNode + 1) / 2) || pointCount == ((maxPointsInLeafNode + 1) / 2) + ((lastNodePointCount + 1) / 2) || pointCount == 4 * ((maxPointsInLeafNode + 1) / 2) || pointCount == 3 * ((maxPointsInLeafNode + 1) / 2) + ((lastNodePointCount + 1) / 2));
        long docCount = points.EstimateDocCount(onePointMatchVisitor);
        if (multiValues)
        {
            AssertEquals(docCount, (long)((docCount * (1D - Math.Pow((numDocs - pointCount) / points.Count()(), points.Count()() / docCount)))));
        }
        else
        {
            AssertEquals(Math.Min(pointCount, numDocs), docCount);
        }

        r.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor3 : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public void Visit(int docID, byte[] packedValue)
        {
        }

        public void Visit(int docID)
        {
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_INSIDE_QUERY;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor4 : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public void Visit(int docID, byte[] packedValue)
        {
        }

        public void Visit(int docID)
        {
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            return Relation.CELL_OUTSIDE_QUERY;
        }
    }

    private sealed class AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor5 : Org.Apache.Lucene.Index.PointValues.IntersectVisitor
    {
        public void Visit(int docID, byte[] packedValue)
        {
        }

        public void Visit(int docID)
        {
        }

        public Org.Apache.Lucene.Index.PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            for (int dim = 0; dim < 2; ++dim)
            {
                if (Arrays.CompareUnsigned(uniquePointValue[dim], 0, 3, maxPackedValue, dim * 3, dim * 3 + 3) > 0 || DummyArrays.CompareUnsigned(uniquePointValue[dim], 0, 3, minPackedValue, dim * 3, dim * 3 + 3) < 0)
                {
                    return Relation.CELL_OUTSIDE_QUERY;
                }
            }

            return Relation.CELL_CROSSES_QUERY;
        }

        private readonly byte[][] uniquePointValue;
        public AnonymousOrgApacheLuceneIndexPointValuesIntersectVisitor5(byte[][] uniquePointValue)
        {
            this.uniquePointValue = uniquePointValue;
        }
    }
}
