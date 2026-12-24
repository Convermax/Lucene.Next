using Lucene.Documents;
using Lucene.Geo;
using Lucene.Tests.Geo;

namespace Lucene.Search;

public class TestLatLonDocValuesQueries : BaseGeoPointTestCase
{
    protected override void AddPointToDoc(string field, Lucene.Documents.Document doc, double lat, double lon)
    {
        doc.Add(new LatLonDocValuesField(field, lat, lon));
    }

    protected override Query NewRectQuery(string field, double minLat, double maxLat, double minLon, double maxLon)
    {
        return LatLonDocValuesField.NewSlowBoxQuery(field, minLat, maxLat, minLon, maxLon);
    }

    protected override Query NewDistanceQuery(string field, double centerLat, double centerLon, double radiusMeters)
    {
        return LatLonDocValuesField.NewSlowDistanceQuery(field, centerLat, centerLon, radiusMeters);
    }

    protected override Query NewPolygonQuery(string field, params Polygon[] polygons)
    {
        return LatLonDocValuesField.NewSlowPolygonQuery(field, polygons);
    }

    protected override Query NewGeometryQuery(string field, params LatLonGeometry[] geometry)
    {
        return LatLonDocValuesField.NewSlowGeometryQuery(field, ShapeField.QueryRelation.INTERSECTS, geometry);
    }

    protected override double QuantizeLat(double latRaw)
    {
        return GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(latRaw));
    }

    protected override double QuantizeLon(double lonRaw)
    {
        return GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(lonRaw));
    }
}
