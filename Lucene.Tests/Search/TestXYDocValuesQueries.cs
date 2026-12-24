using Lucene.Documents;
using Lucene.Geo;
using Lucene.Tests.Geo;

namespace Lucene.Search;

public class TestXYDocValuesQueries : BaseXYPointTestCase
{
    protected override void AddPointToDoc(string field, Lucene.Documents.Document doc, float x, float y)
    {
        doc.Add(new XYDocValuesField(field, x, y));
    }

    protected override Query NewRectQuery(string field, float minX, float maxX, float minY, float maxY)
    {
        return XYDocValuesField.NewSlowBoxQuery(field, minX, maxX, minY, maxY);
    }

    protected override Query NewDistanceQuery(string field, float centerX, float centerY, float radius)
    {
        return XYDocValuesField.NewSlowDistanceQuery(field, centerX, centerY, radius);
    }

    protected override Query NewPolygonQuery(string field, params XYPolygon[] polygons)
    {
        return XYDocValuesField.NewSlowPolygonQuery(field, polygons);
    }

    protected override Query NewGeometryQuery(string field, params XYGeometry[] geometries)
    {
        return XYDocValuesField.NewSlowGeometryQuery(field, geometries);
    }
}
