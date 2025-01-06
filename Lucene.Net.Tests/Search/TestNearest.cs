using Lucene.Document;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Geo;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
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

namespace Lucene.Search;
public class TestNearest : LuceneTestCase
{
    public virtual void TestNearestNeighborWithDeletedDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, GetIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LatLonPoint("point", 40.0, 50.0));
        doc.Add(new StringField("id", "0", Field.Store.YES));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new LatLonPoint("point", 45.0, 55.0));
        doc.Add(new StringField("id", "1", Field.Store.YES));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader r = w.GetReader();
        // can't wrap because we require Lucene60PointsFormat directly but e.g. ParallelReader wraps
        // with its own points impl:
        IndexSearcher s = NewSearcher(r, false);
        FieldDoc hit = (FieldDoc)(LatLonPoint.Nearest(s, "point", 40.0, 50.0, 1).scoreDocs[0]);
        AssertEquals("0", r.StoredFields().Document(hit.doc).GetField("id").StringValue());
        r.Dispose();
        w.DeleteDocuments(new Term("id", "0"));
        r = w.GetReader();
        // can't wrap because we require Lucene60PointsFormat directly but e.g. ParallelReader wraps
        // with its own points impl:
        s = NewSearcher(r, false);
        hit = (FieldDoc)(LatLonPoint.Nearest(s, "point", 40.0, 50.0, 1).scoreDocs[0]);
        AssertEquals("1", r.StoredFields().Document(hit.doc).GetField("id").StringValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNearestNeighborWithAllDeletedDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, GetIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LatLonPoint("point", 40.0, 50.0));
        doc.Add(new StringField("id", "0", Field.Store.YES));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new LatLonPoint("point", 45.0, 55.0));
        doc.Add(new StringField("id", "1", Field.Store.YES));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader r = w.GetReader();
        // can't wrap because we require Lucene60PointsFormat directly but e.g. ParallelReader wraps
        // with its own points impl:
        IndexSearcher s = NewSearcher(r, false);
        FieldDoc hit = (FieldDoc)(LatLonPoint.Nearest(s, "point", 40.0, 50.0, 1).scoreDocs[0]);
        AssertEquals("0", r.StoredFields().Document(hit.doc).GetField("id").StringValue());
        r.Dispose();
        w.DeleteDocuments(new Term("id", "0"));
        w.DeleteDocuments(new Term("id", "1"));
        r = w.GetReader();
        // can't wrap because we require Lucene60PointsFormat directly but e.g. ParallelReader wraps
        // with its own points impl:
        s = NewSearcher(r, false);
        AssertEquals(0, LatLonPoint.Nearest(s, "point", 40.0, 50.0, 1).scoreDocs.Length);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestTieBreakByDocID()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, GetIndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new LatLonPoint("point", 40.0, 50.0));
        doc.Add(new StringField("id", "0", Field.Store.YES));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new LatLonPoint("point", 40.0, 50.0));
        doc.Add(new StringField("id", "1", Field.Store.YES));
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(w);
        // can't wrap because we require Lucene60PointsFormat directly but e.g. ParallelReader wraps
        // with its own points impl:
        ScoreDoc[] hits = LatLonPoint.Nearest(NewSearcher(r, false), "point", 45.0, 50.0, 2).scoreDocs;
        AssertEquals("0", r.StoredFields().Document(hits[0].doc).GetField("id").StringValue());
        AssertEquals("1", r.StoredFields().Document(hits[1].doc).GetField("id").StringValue());
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestNearestNeighborWithNoDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, GetIndexWriterConfig());
        Lucene.Index.DirectoryReader r = w.GetReader();
        // can't wrap because we require Lucene60PointsFormat directly but e.g. ParallelReader wraps
        // with its own points impl:
        AssertEquals(0, LatLonPoint.Nearest(NewSearcher(r, false), "point", 40.0, 50.0, 1).scoreDocs.Length);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private double QuantizeLat(double latRaw)
    {
        return GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(latRaw));
    }

    private double QuantizeLon(double lonRaw)
    {
        return GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(lonRaw));
    }

    public virtual void TestNearestNeighborRandom()
    {
        int numPoints = AtLeast(1000);
        Lucene.Store.Directory dir;
        if (numPoints > 100000)
        {
            dir = NewFSDirectory(CreateTempDir(GetType().GetSimpleName()));
        }
        else
        {
            dir = NewDirectory();
        }

        double[] lats = new double[numPoints];
        double[] lons = new double[numPoints];
        Lucene.Index.IndexWriterConfig iwc = GetIndexWriterConfig();
        iwc.SetMergePolicy(NewLogMergePolicy());
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        for (int id = 0; id < numPoints; id++)
        {
            lats[id] = QuantizeLat(GeoTestUtil.NextLatitude());
            lons[id] = QuantizeLon(GeoTestUtil.NextLongitude());
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new LatLonPoint("point", lats[id], lons[id]));
            doc.Add(new LatLonDocValuesField("point", lats[id], lons[id]));
            doc.Add(new StoredField("id", id));
            w.AddDocument(doc);
        }

        if (Random().NextBoolean())
        {
            w.ForceMerge(1);
        }

        Lucene.Index.DirectoryReader r = w.GetReader();
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: reader=" + r);
        }

        // can't wrap because we require Lucene60PointsFormat directly but e.g. ParallelReader wraps
        // with its own points impl:
        IndexSearcher s = NewSearcher(r, false);
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nTEST: iter=" + iter);
            }

            double pointLat = GeoTestUtil.NextLatitude();
            double pointLon = GeoTestUtil.NextLongitude();
            // dumb brute force search to get the expected result:
            FieldDoc[] expectedHits = new FieldDoc[lats.Length];
            for (int id = 0; id < lats.Length; id++)
            {
                double distance = SloppyMath.HaversinMeters(pointLat, pointLon, lats[id], lons[id]);
                FieldDoc hit = new FieldDoc(id, 0.0F, new object[] { Double.ValueOf(distance) });
                expectedHits[id] = hit;
            }

            DummyArrays.Sort(expectedHits, new AnonymousIComparer());
            int topN = TestUtil.NextInt(Random(), 1, lats.Length);
            if (VERBOSE)
            {
                DummySystem.@out.Println("\nhits for pointLat=" + pointLat + " pointLon=" + pointLon);
            }

            // Also test with MatchAllDocsQuery, sorting by distance:
            TopFieldDocs fieldDocs = s.Search(MatchAllDocsQuery.INSTANCE, topN, new Sort(LatLonDocValuesField.NewDistanceSort("point", pointLat, pointLon)));
            ScoreDoc[] hits = LatLonPoint.Nearest(s, "point", pointLat, pointLon, topN).scoreDocs;
            StoredFields storedFields = r.StoredFields();
            for (int i = 0; i < topN; i++)
            {
                FieldDoc expected = expectedHits[i];
                FieldDoc expected2 = (FieldDoc)(fieldDocs.scoreDocs[i]);
                FieldDoc actual = (FieldDoc)(hits[i]);
                Lucene.Document.Document actualDoc = storedFields.Document(actual.doc);
                if (VERBOSE)
                {
                    DummySystem.@out.Println("hit " + i);
                    DummySystem.@out.Println("  expected id=" + expected.doc + " lat=" + lats[expected.doc] + " lon=" + lons[expected.doc] + " distance=" + ((double)(expected.fields[0])).DoubleValue() + " meters");
                    DummySystem.@out.Println("  actual id=" + actualDoc.GetField("id") + " distance=" + actual.fields[0] + " meters");
                }

                AssertEquals(expected.doc, actual.doc);
                AssertEquals(((double)(expected.fields[0])).DoubleValue(), ((double)(actual.fields[0])).DoubleValue(), 0.0);
                AssertEquals(expected2.doc, actual.doc);
                AssertEquals(((double)(expected2.fields[0])).DoubleValue(), ((double)(actual.fields[0])).DoubleValue(), 0.0);
            }
        }

        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousIComparer : IComparer<FieldDoc>
    {
        public int Compare(FieldDoc a, FieldDoc b)
        {
            int cmp = Double.Compare(((double)(a.fields[0])).DoubleValue(), ((double)(b.fields[0])).DoubleValue());
            if (cmp != 0)
            {
                return cmp;
            }

            // tie break by smaller docID:
            return a.doc - b.doc;
        }
    }

    private Lucene.Index.IndexWriterConfig GetIndexWriterConfig()
    {
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.SetCodec(TestUtil.GetDefaultCodec());
        return iwc;
    }
}