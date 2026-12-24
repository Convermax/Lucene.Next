using Lucene.Geo;
using Lucene.Index;

namespace Lucene.Documents;

public class TestXYPointShapeDVQueries : BaseXYShapeDocValueTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override Lucene.Documents.Field[] CreateIndexableFields(string field, object shape)
    {
        XYPoint point = (XYPoint)(shape);
        Lucene.Documents.Field[] fields = new Lucene.Documents.Field[1];
        fields[0] = XYShape.CreateDocValueField(FIELD_NAME, point.GetX(), point.GetY());
        return fields;
    }

    protected override Validator GetValidator()
    {
        return new TestXYPointShapeQueries.PointValidator(this.ENCODER);
    }

    /// <summary>
    /// test random line queries
    /// </summary>
    protected override void VerifyRandomLineQueries(IndexReader reader, params object[] shapes)
    {
    }

    /// <summary>
    /// test random polygon queries
    /// </summary>
    protected override void VerifyRandomPolygonQueries(IndexReader reader, params object[] shapes)
    {
    }

    /// <summary>
    /// test random point queries
    /// </summary>
    protected override void VerifyRandomPointQueries(IndexReader reader, params object[] shapes)
    {
    }

    /// <summary>
    /// test random distance queries
    /// </summary>
    protected override void VerifyRandomDistanceQueries(IndexReader reader, params object[] shapes)
    {
    }
}
