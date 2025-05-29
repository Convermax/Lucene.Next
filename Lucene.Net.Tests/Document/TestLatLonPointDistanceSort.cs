using static Org.Apache.Lucene.Geo.GeoEncodingUtils;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Geo;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Document;
public class TestLatLonPointDistanceSort : LuceneTestCase
{
    /// <summary>
    /// Add three points and sort by distance
    /// </summary>
    public virtual void TestDistanceSort()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        // add some docs
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new LatLonDocValuesField("location", 40.759011, -73.9844722));
        iw.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new LatLonDocValuesField("location", 40.718266, -74.007819));
        iw.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new LatLonDocValuesField("location", 40.7051157, -74.0088305));
        iw.AddDocument(doc);
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        Sort sort = new Sort(LatLonDocValuesField.NewDistanceSort("location", 40.7143528, -74.0059731));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 3, sort);
        FieldDoc d = (FieldDoc)(td.scoreDocs[0]);
        AssertEquals(462.1028401330431, (double)(d.fields[0]), 0.0D);
        d = (FieldDoc)(td.scoreDocs[1]);
        AssertEquals(1054.9842850974826, (double)(d.fields[0]), 0.0D);
        d = (FieldDoc)(td.scoreDocs[2]);
        AssertEquals(5285.881528419706, (double)(d.fields[0]), 0.0D);
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Add two points (one doc missing) and sort by distance
    /// </summary>
    public virtual void TestMissingLast()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        // missing
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        iw.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new LatLonDocValuesField("location", 40.718266, -74.007819));
        iw.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new LatLonDocValuesField("location", 40.7051157, -74.0088305));
        iw.AddDocument(doc);
        IndexReader reader = iw.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        iw.Dispose();
        Sort sort = new Sort(LatLonDocValuesField.NewDistanceSort("location", 40.7143528, -74.0059731));
        TopDocs td = searcher.Search(new MatchAllDocsQuery(), 3, sort);
        FieldDoc d = (FieldDoc)(td.scoreDocs[0]);
        AssertEquals(462.1028401330431D, (double)(d.fields[0]), 0.0D);
        d = (FieldDoc)(td.scoreDocs[1]);
        AssertEquals(1054.9842850974826, (double)(d.fields[0]), 0.0D);
        d = (FieldDoc)(td.scoreDocs[2]);
        AssertEquals(Double.POSITIVE_INFINITY, (double)(d.fields[0]), 0.0D);
        reader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// Run a few iterations with just 10 docs, hopefully easy to debug
    /// </summary>
    public virtual void TestRandom()
    {
        for (int iters = 0; iters < 100; iters++)
        {
            DoRandomTest(10, 100);
        }
    }

    /// <summary>
    /// Runs with thousands of docs
    /// </summary>
    public virtual void TestRandomHuge()
    {
        for (int iters = 0; iters < 10; iters++)
        {
            DoRandomTest(2000, 100);
        }
    }

    // result class used for testing. holds an id+distance.
    // we sort these with DummyArrays.sort and compare with lucene's results
    internal class Result : IComparable<Result>
    {
        internal int id;
        internal double distance;
        internal Result(int id, double distance)
        {
            this.id = id;
            this.distance = distance;
        }

        public virtual int CompareTo(Result o)
        {
            int cmp = Double.Compare(distance, o.distance);
            if (cmp == 0)
            {
                return Integer.Compare(id, o.id);
            }

            return cmp;
        }

        public override int GetHashCode()
        {
            int prime = 31;
            int result = 1;
            long temp;
            temp = BitConverter.DoubleToInt64Bits(distance);
            result = prime * result + (int)((temp ^ (temp >>> 32)));
            result = prime * result + id;
            return result;
        }

        public override bool Equals(object obj)
        {
            if (this == obj)
                return true;
            if (obj == null)
                return false;
            if (GetType() != obj.GetType())
                return false;
            Result other = (Result)(obj);
            if (BitConverter.DoubleToInt64Bits(distance) != BitConverter.DoubleToInt64Bits(other.distance))
                return false;
            if (id != other.id)
                return false;
            return true;
        }

        public override string ToString()
        {
            return "Result [id=" + id + ", distance=" + distance + "]";
        }
    }

    private void DoRandomTest(int numDocs, int numQueries)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        // else seeds may not to reproduce:
        iwc.SetMergeScheduler(new SerialMergeScheduler());
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        for (int i = 0; i < numDocs; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StoredField("id", i));
            doc.Add(new NumericDocValuesField("id", i));
            if (Random().NextInt(10) > 7)
            {
                double latRaw = GeoTestUtil.NextLatitude();
                double lonRaw = GeoTestUtil.NextLongitude();
                // pre-normalize up front, so we can just use quantized value for testing and do simple
                // exact comparisons
                double lat = DecodeLatitude(EncodeLatitude(latRaw));
                double lon = DecodeLongitude(EncodeLongitude(lonRaw));
                doc.Add(new LatLonDocValuesField("field", lat, lon));
                doc.Add(new StoredField("lat", lat));
                doc.Add(new StoredField("lon", lon));
            }

            // otherwise "missing"
            writer.AddDocument(doc);
        }

        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        StoredFields storedFields = reader.StoredFields();
        for (int i = 0; i < numQueries; i++)
        {
            double lat = GeoTestUtil.NextLatitude();
            double lon = GeoTestUtil.NextLongitude();
            double missingValue = Double.POSITIVE_INFINITY;
            Result[] expected = new Result[reader.MaxDoc()];
            for (int doc = 0; doc < reader.MaxDoc(); doc++)
            {
                Org.Apache.Lucene.Document.Document targetDoc = storedFields.Document(doc);
                double distance;
                if (targetDoc.GetField("lat") == null)
                {
                    // missing
                    distance = missingValue;
                }
                else
                {
                    double docLatitude = targetDoc.GetField("lat").NumericValue().DoubleValue();
                    double docLongitude = targetDoc.GetField("lon").NumericValue().DoubleValue();
                    distance = SloppyMath.HaversinMeters(lat, lon, docLatitude, docLongitude);
                }

                int id = targetDoc.GetField("id").NumericValue().IntValue();
                expected[doc] = new Result(id, distance);
            }

            DummyArrays.Sort(expected);
            // randomize the topN a bit
            int topN = TestUtil.NextInt(Random(), 1, reader.MaxDoc());
            // sort by distance, then ID
            SortField distanceSort = LatLonDocValuesField.NewDistanceSort("field", lat, lon);
            distanceSort.SetMissingValue(missingValue);
            Sort sort = new Sort(distanceSort, new SortField("id", SortField.Type.INT));
            TopDocs topDocs = searcher.Search(new MatchAllDocsQuery(), topN, sort);
            for (int resultNumber = 0; resultNumber < topN; resultNumber++)
            {
                FieldDoc fieldDoc = (FieldDoc)(topDocs.scoreDocs[resultNumber]);
                Result actual = new Result((int)(fieldDoc.fields[1]), (double)(fieldDoc.fields[0]));
                AssertEquals(expected[resultNumber], actual);
            }

            // get page2 with searchAfter()
            if (topN < reader.MaxDoc())
            {
                int page2 = TestUtil.NextInt(Random(), 1, reader.MaxDoc() - topN);
                TopDocs topDocs2 = searcher.SearchAfter(topDocs.scoreDocs[topN - 1], new MatchAllDocsQuery(), page2, sort);
                for (int resultNumber = 0; resultNumber < page2; resultNumber++)
                {
                    FieldDoc fieldDoc = (FieldDoc)(topDocs2.scoreDocs[resultNumber]);
                    Result actual = new Result((int)(fieldDoc.fields[1]), (double)(fieldDoc.fields[0]));
                    AssertEquals(expected[topN + resultNumber], actual);
                }
            }
        }

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }
}