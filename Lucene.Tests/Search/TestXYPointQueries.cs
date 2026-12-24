using Lucene.Documents;
using Lucene.Geo;
using Lucene.Tests.Geo;

namespace Lucene.Search;

public class TestXYPointQueries : BaseXYPointTestCase
{
    protected override void AddPointToDoc(string field, Lucene.Documents.Document doc, float x, float y)
    {
        doc.Add(new XYPointField(field, x, y));
    }

    protected override Query NewRectQuery(string field, float minX, float maxX, float minY, float maxY)
    {
        return XYPointField.NewBoxQuery(field, minX, maxX, minY, maxY);
    }

    protected override Query NewDistanceQuery(string field, float centerX, float centerY, float radius)
    {
        return XYPointField.NewDistanceQuery(field, centerX, centerY, radius);
    }

    protected override Query NewPolygonQuery(string field, params XYPolygon[] polygons)
    {
        return XYPointField.NewPolygonQuery(field, polygons);
    }

    protected override Query NewGeometryQuery(string field, params XYGeometry[] geometries)
    {
        return XYPointField.NewGeometryQuery(field, geometries);
    }
}
