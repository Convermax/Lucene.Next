using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Geo;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Geo;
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

namespace Org.Apache.Lucene.Search;
public class TestLatLonPointQueries : BaseGeoPointTestCase
{
    protected override void AddPointToDoc(string field, Org.Apache.Lucene.Document.Document doc, double lat, double lon)
    {
        doc.Add(new LatLonPoint(field, lat, lon));
    }

    protected override Query NewRectQuery(string field, double minLat, double maxLat, double minLon, double maxLon)
    {
        return LatLonPoint.NewBoxQuery(field, minLat, maxLat, minLon, maxLon);
    }

    protected override Query NewDistanceQuery(string field, double centerLat, double centerLon, double radiusMeters)
    {
        return LatLonPoint.NewDistanceQuery(field, centerLat, centerLon, radiusMeters);
    }

    protected override Query NewPolygonQuery(string field, params Polygon[] polygons)
    {
        return LatLonPoint.NewPolygonQuery(field, polygons);
    }

    protected override Query NewGeometryQuery(string field, params LatLonGeometry[] geometry)
    {
        return LatLonPoint.NewGeometryQuery(field, ShapeField.QueryRelation.INTERSECTS, geometry);
    }

    protected override double QuantizeLat(double latRaw)
    {
        return GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(latRaw));
    }

    protected override double QuantizeLon(double lonRaw)
    {
        return GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(lonRaw));
    }

    public virtual void TestDistanceQueryWithInvertedIntersection()
    {
        int numMatchingDocs = AtLeast(10 * BKDConfig.DEFAULT_MAX_POINTS_IN_LEAF_NODE);
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        {
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int i = 0; i < numMatchingDocs; ++i)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    AddPointToDoc("field", doc, 18.313694, -65.227444);
                    w.AddDocument(doc);
                }

                // Add a handful of docs that don't match
                for (int i = 0; i < 11; ++i)
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    AddPointToDoc("field", doc, 10, -65.227444);
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader r = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(r);
                AssertEquals(numMatchingDocs, searcher.Count(NewDistanceQuery("field", 18, -65, 50000)));
            }
        }
    }
}