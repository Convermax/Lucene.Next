using Lucene.Geo;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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

namespace Lucene.Document;
public class TestLatLonPointDistanceFeatureQuery : LuceneTestCase
{
    public virtual void TestEqualsAndHashcode()
    {
        Query q1 = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 10, 10, 5);
        Query q2 = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 10, 10, 5);
        QueryUtils.CheckEqual(q1, q2);
        Query q3 = LatLonPoint.NewDistanceFeatureQuery("bar", 3, 10, 10, 5);
        QueryUtils.CheckUnequal(q1, q3);
        Query q4 = LatLonPoint.NewDistanceFeatureQuery("foo", 4, 10, 10, 5);
        QueryUtils.CheckUnequal(q1, q4);
        Query q5 = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 9, 10, 5);
        QueryUtils.CheckUnequal(q1, q5);
        Query q6 = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 10, 9, 5);
        QueryUtils.CheckUnequal(q1, q6);
        Query q7 = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 10, 10, 6);
        QueryUtils.CheckUnequal(q1, q7);
    }

    public virtual void TestBasics()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        w.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        LatLonPoint point = new LatLonPoint("foo", 0.0, 0.0);
        doc.Add(point);
        LatLonDocValuesField docValue = new LatLonDocValuesField("foo", 0.0, 0.0);
        doc.Add(docValue);
        // 5k
        double pivotDistance = 5000;
        point.SetLocationValue(-7, -7);
        docValue.SetLocationValue(-7, -7);
        w.AddDocument(doc);
        point.SetLocationValue(9, 9);
        docValue.SetLocationValue(9, 9);
        w.AddDocument(doc);
        point.SetLocationValue(8, 8);
        docValue.SetLocationValue(8, 8);
        w.AddDocument(doc);
        point.SetLocationValue(4, 4);
        docValue.SetLocationValue(4, 4);
        w.AddDocument(doc);
        point.SetLocationValue(-1, -1);
        docValue.SetLocationValue(-1, -1);
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 10, 10, pivotDistance);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(2, null, 1);
        TopDocs topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.scoreDocs.Length);
        double distance1 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(9)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(9)), 10, 10);
        double distance2 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(8)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(8)), 10, 10);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(1, (float)((3F * (pivotDistance / (pivotDistance + distance1))))), new ScoreDoc(2, (float)((3F * (pivotDistance / (pivotDistance + distance2))))) }, topHits.scoreDocs);
        distance1 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(9)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(9)), 9, 9);
        distance2 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(8)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(8)), 9, 9);
        q = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 9, 9, pivotDistance);
        collectorManager = new TopScoreDocCollectorManager(2, 1);
        topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.scoreDocs.Length);
        CheckHits.CheckExplanations(q, "", searcher);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(1, (float)((3F * (pivotDistance / (pivotDistance + distance1))))), new ScoreDoc(2, (float)((3F * (pivotDistance / (pivotDistance + distance2))))) }, topHits.scoreDocs);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestCrossesDateLine()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        w.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        LatLonPoint point = new LatLonPoint("foo", 0.0, 0.0);
        doc.Add(point);
        LatLonDocValuesField docValue = new LatLonDocValuesField("foo", 0.0, 0.0);
        doc.Add(docValue);
        // 5k
        double pivotDistance = 5000;
        point.SetLocationValue(0, -179);
        docValue.SetLocationValue(0, -179);
        w.AddDocument(doc);
        point.SetLocationValue(0, 176);
        docValue.SetLocationValue(0, 176);
        w.AddDocument(doc);
        point.SetLocationValue(0, -150);
        docValue.SetLocationValue(0, -150);
        w.AddDocument(doc);
        point.SetLocationValue(0, -140);
        docValue.SetLocationValue(0, -140);
        w.AddDocument(doc);
        point.SetLocationValue(0, 140);
        docValue.SetLocationValue(1, 140);
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 0, 179, pivotDistance);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(2, 1);
        TopDocs topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.scoreDocs.Length);
        double distance1 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(0)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(-179)), 0, 179);
        double distance2 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(0)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(176)), 0, 179);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(0, (float)((3F * (pivotDistance / (pivotDistance + distance1))))), new ScoreDoc(1, (float)((3F * (pivotDistance / (pivotDistance + distance2))))) }, topHits.scoreDocs);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMissingField()
    {
        IndexReader reader = new MultiReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 10, 10, 5000);
        TopDocs topHits = searcher.Search(q, 2);
        AssertEquals(0, topHits.totalHits.value);
    }

    public virtual void TestMissingValue()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        w.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        LatLonPoint point = new LatLonPoint("foo", 0, 0);
        doc.Add(point);
        LatLonDocValuesField docValue = new LatLonDocValuesField("foo", 0, 0);
        doc.Add(docValue);
        point.SetLocationValue(3, 3);
        docValue.SetLocationValue(3, 3);
        w.AddDocument(doc);
        w.AddDocument(new Lucene.Document.Document());
        point.SetLocationValue(7, 7);
        docValue.SetLocationValue(7, 7);
        w.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 10, 10, 5);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(3, 1);
        TopDocs topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.scoreDocs.Length);
        double distance1 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(7)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(7)), 10, 10);
        double distance2 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(3)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(3)), 10, 10);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(2, (float)((3F * (5.0/ (5.0+ distance1))))), new ScoreDoc(0, (float)((3F * (5.0 / (5.0 + distance2))))) }, topHits.scoreDocs);
        CheckHits.CheckExplanations(q, "", searcher);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMultiValued()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        w.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        foreach (double[] point in new double[][]
        {
            new double[]
            {
                0,
                0
            },
            new double[]
            {
                30,
                30
            },
            new double[]
            {
                60,
                60
            }
        }

        )
        {
            doc.Add(new LatLonPoint("foo", point[0], point[1]));
            doc.Add(new LatLonDocValuesField("foo", point[0], point[1]));
        }

        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        foreach (double[] point in new double[][]
        {
            new double[]
            {
                45,
                0
            },
            new double[]
            {
                -45,
                0
            },
            new double[]
            {
                -90,
                0
            },
            new double[]
            {
                90,
                0
            }
        }

        )
        {
            doc.Add(new LatLonPoint("foo", point[0], point[1]));
            doc.Add(new LatLonDocValuesField("foo", point[0], point[1]));
        }

        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        foreach (double[] point in new double[][]
        {
            new double[]
            {
                0,
                90
            },
            new double[]
            {
                0,
                -90
            },
            new double[]
            {
                0,
                180
            },
            new double[]
            {
                0,
                -180
            }
        }

        )
        {
            doc.Add(new LatLonPoint("foo", point[0], point[1]));
            doc.Add(new LatLonDocValuesField("foo", point[0], point[1]));
        }

        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        foreach (double[] point in new double[][]
        {
            new double[]
            {
                3,
                2
            }
        }

        )
        {
            doc.Add(new LatLonPoint("foo", point[0], point[1]));
            doc.Add(new LatLonDocValuesField("foo", point[0], point[1]));
        }

        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        foreach (double[] point in new double[][]
        {
            new double[]
            {
                45,
                45
            },
            new double[]
            {
                -45,
                -45
            }
        }

        )
        {
            doc.Add(new LatLonPoint("foo", point[0], point[1]));
            doc.Add(new LatLonDocValuesField("foo", point[0], point[1]));
        }

        w.AddDocument(doc);
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        Query q = LatLonPoint.NewDistanceFeatureQuery("foo", 3, 0, 0, 200);
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(2, 1);
        TopDocs topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.scoreDocs.Length);
        double distance1 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(0)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(0)), 0, 0);
        double distance2 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(3)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(2)), 0, 0);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(0, (float)((3F * (200 / (200 + distance1))))), new ScoreDoc(3, (float)((3F * (200 / (200 + distance2))))) }, topHits.scoreDocs);
        q = LatLonPoint.NewDistanceFeatureQuery("foo", 3, -90, 0, 10000.0);
        collectorManager = new TopScoreDocCollectorManager(2, 1);
        topHits = searcher.Search(q, collectorManager);
        AssertEquals(2, topHits.scoreDocs.Length);
        CheckHits.CheckExplanations(q, "", searcher);
        distance1 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(-90)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(0)), -90, 0);
        distance2 = SloppyMath.HaversinMeters(GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(-45)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(-45)), -90, 0);
        CheckHits.CheckEqual(q, new ScoreDoc[] { new ScoreDoc(1, (float)((3F * (10000.0/ (10000.0+ distance1))))), new ScoreDoc(4, (float)((3F * (10000.0/ (10000.0+ distance2))))) }, topHits.scoreDocs);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandom()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        LatLonPoint point = new LatLonPoint("foo", 0.0, 0.0);
        doc.Add(point);
        LatLonDocValuesField docValue = new LatLonDocValuesField("foo", 0.0, 0.0);
        doc.Add(docValue);
        int numDocs = AtLeast(1000);
        for (int i = 0; i < numDocs; ++i)
        {
            double lat = Random().NextDouble() * 180 - 90;
            double lon = Random().NextDouble() * 360 - 180;
            point.SetLocationValue(lat, lon);
            docValue.SetLocationValue(lat, lon);
            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        IndexSearcher searcher = NewSearcher(reader);
        int numIters = AtLeast(3);
        for (int iter = 0; iter < numIters; ++iter)
        {
            double lat = Random().NextDouble() * 180 - 90;
            double lon = Random().NextDouble() * 360 - 180;
            double pivotDistance = Random().NextDouble() * Random().NextDouble() * Math.PI * GeoUtils.EARTH_MEAN_RADIUS_METERS;
            float boost = (1 + Random().NextInt(10)) / 3F;
            Query q = LatLonPoint.NewDistanceFeatureQuery("foo", boost, lat, lon, pivotDistance);
            CheckHits.CheckTopScores(Random(), q, searcher);
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestCompareSorting()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy()));
        w.w.GetConfig().GetCodec().CompoundFormat().SetShouldUseCompoundFile(Random().NextBoolean());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        LatLonPoint point = new LatLonPoint("foo", 0.0, 0.0);
        doc.Add(point);
        LatLonDocValuesField docValue = new LatLonDocValuesField("foo", 0.0, 0.0);
        doc.Add(docValue);
        int numDocs = AtLeast(2048);
        for (int i = 0; i < numDocs; ++i)
        {
            double sublat = Random().NextDouble() * 180 - 90;
            double sublon = Random().NextDouble() * 360 - 180;
            point.SetLocationValue(sublat, sublon);
            docValue.SetLocationValue(sublat, sublon);
            w.AddDocument(doc);
        }

        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        double lat = Random().NextDouble() * 180 - 90;
        double lon = Random().NextDouble() * 360 - 180;
        double pivotDistance = Random().NextDouble() * Random().NextDouble() * GeoUtils.EARTH_MEAN_RADIUS_METERS * Math.PI;
        float boost = (1 + Random().NextInt(10)) / 3F;
        Query query1 = LatLonPoint.NewDistanceFeatureQuery("foo", boost, lat, lon, pivotDistance);
        Sort sort1 = new Sort(SortField.FIELD_SCORE, LatLonDocValuesField.NewDistanceSort("foo", lat, lon));
        Query query2 = MatchAllDocsQuery.INSTANCE;
        Sort sort2 = new Sort(LatLonDocValuesField.NewDistanceSort("foo", lat, lon));
        TopDocs topDocs1 = searcher.Search(query1, 10, sort1);
        TopDocs topDocs2 = searcher.Search(query2, 10, sort2);
        for (int i = 0; i < 10; i++)
        {
            AssertTrue(topDocs1.scoreDocs[i].doc == topDocs2.scoreDocs[i].doc);
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }
}