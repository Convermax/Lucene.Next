using Lucene.Documents;
using Lucene.Geo;
using Lucene.Index;
using Lucene.Tests.Geo;
using Lucene.Util.Bkd;

namespace Lucene.Search;

public class TestLatLonPointQueries : BaseGeoPointTestCase
{
    protected override void AddPointToDoc(string field, Lucene.Documents.Document doc, double lat, double lon)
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
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                for (int i = 0; i < numMatchingDocs; ++i)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
                    AddPointToDoc("field", doc, 18.313694, -65.227444);
                    w.AddDocument(doc);
                }

                // Add a handful of docs that don't match
                for (int i = 0; i < 11; ++i)
                {
                    Lucene.Documents.Document doc = new Lucene.Documents.Document();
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
