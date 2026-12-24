using Lucene.Geo;
using Lucene.Search;

namespace Lucene.Documents;

public abstract class BaseLatLonDocValueTestCase : BaseLatLonSpatialTestCase
{
    protected override Query NewRectQuery(string field, Lucene.Documents.ShapeField.QueryRelation queryRelation, double minLon, double maxLon, double minLat, double maxLat)
    {
        return LatLonDocValuesField.NewSlowGeometryQuery(field, queryRelation, new Rectangle(minLat, maxLat, minLon, maxLon));
    }

    protected override Query NewLineQuery(string field, Lucene.Documents.ShapeField.QueryRelation queryRelation, params object[] lines)
    {
        return LatLonDocValuesField.NewSlowGeometryQuery(field, queryRelation, Arrays.Stream(lines.Cast<LatLonGeometry>()).ToArray());
    }

    protected override Query NewPolygonQuery(string field, Lucene.Documents.ShapeField.QueryRelation queryRelation, params object[] polygons)
    {
        return LatLonDocValuesField.NewSlowGeometryQuery(field, queryRelation, Arrays.Stream(polygons.Cast<LatLonGeometry>()).ToArray());
    }

    protected override Query NewDistanceQuery(string field, Lucene.Documents.ShapeField.QueryRelation queryRelation, object circle)
    {
        return LatLonDocValuesField.NewSlowGeometryQuery(field, queryRelation, (Circle)(circle));
    }

    protected override Query NewPointsQuery(string field, Lucene.Documents.ShapeField.QueryRelation queryRelation, params object[] points)
    {
        Point[] pointsArray = new Point[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            double[] point = (double[])(points[i]);
            pointsArray[i] = new Point(point[0], point[1]);
        }

        return LatLonDocValuesField.NewSlowGeometryQuery(field, queryRelation, pointsArray);
    }
}
