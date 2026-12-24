using Lucene.Geo;
using Lucene.Index;

namespace Lucene.Documents;

public class TestLatLonLineShapeDVQueries : BaseLatLonShapeDocValueTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.LINE;
    }

    protected override Lucene.Documents.Field[] CreateIndexableFields(string field, object shape)
    {
        Line line = (Line)(shape);
        Lucene.Documents.Field[] fields = new Lucene.Documents.Field[1];
        fields[0] = LatLonShape.CreateDocValueField(FIELD_NAME, line);
        return fields;
    }

    protected override Validator GetValidator()
    {
        return new TestLatLonLineShapeQueries.LineValidator(this.ENCODER);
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
