using Lucene.Geo;
using Lucene.Index;

namespace Lucene.Documents;

public class TestLatLonLineShapeDVQueries : BaseLatLonShapeDocValueTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Line;
    }

    protected override Field[] CreateIndexableFields(string field, object shape)
    {
        Line line = (Line)shape;
        Field[] fields = new Field[1];
        fields[0] = LatLonShape.CreateDocValueField(FieldName, line);
        return fields;
    }

    protected override Validator GetValidator()
    {
        return new TestLatLonLineShapeQueries.LineValidator(this.encoder);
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
