using J2N;
using Lucene.Geo;
using Lucene.Search;

namespace Lucene.Document;

public abstract class BaseLatLonShapeDocValueTestCase : BaseLatLonSpatialTestCase
{
    protected override ShapeField.QueryRelation[] GetSupportedQueryRelations()
    {
        return new ShapeField.QueryRelation[]
        {
            ShapeField.QueryRelation.INTERSECTS,
            ShapeField.QueryRelation.WITHIN,
            ShapeField.QueryRelation.DISJOINT
        };
    }

    protected override Query NewRectQuery(string field, ShapeField.QueryRelation queryRelation, double minLon, double maxLon, double minLat, double maxLat)
    {
        return LatLonShape.NewSlowDocValuesBoxQuery(field, queryRelation, minLat, maxLat, minLon, maxLon);
    }

    protected override Query NewLineQuery(string field, ShapeField.QueryRelation queryRelation, params object[] lines)
    {
        return ShapeDocValuesField.NewGeometryQuery(field, queryRelation, (object)(DummyArrays.Stream(lines).ToArray()));
    }

    protected override Query NewPolygonQuery(string field, ShapeField.QueryRelation queryRelation, params object[] polygons)
    {
        return ShapeDocValuesField.NewGeometryQuery(field, queryRelation, (object)(DummyArrays.Stream(polygons).ToArray()));
    }

    protected override Query NewPointsQuery(string field, ShapeField.QueryRelation queryRelation, params object[] points)
    {
        return ShapeDocValuesField.NewGeometryQuery(field, queryRelation, (object)(DummyArrays.Stream(points).ToArray()));
    }

    protected override Query NewDistanceQuery(string field, ShapeField.QueryRelation queryRelation, object circle)
    {
        return LatLonShape.NewDistanceQuery(field, queryRelation, (Circle)(circle));
    }
}
