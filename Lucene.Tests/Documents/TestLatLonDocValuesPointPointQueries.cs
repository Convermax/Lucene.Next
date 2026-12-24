using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestLatLonDocValuesPointPointQueries : BaseLatLonDocValueTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override Lucene.Documents.Field[] CreateIndexableFields(string name, object o)
    {
        Point point = (Point)(o);
        Lucene.Documents.Field[] fields = new Lucene.Documents.Field[1];
        fields[0] = new LatLonDocValuesField(FIELD_NAME, point.GetLat(), point.GetLon());
        return fields;
    }

    protected override Validator GetValidator()
    {
        return new TestLatLonPointShapeQueries.PointValidator(this.ENCODER);
    }

    protected class PointValidator : Validator
    {
        protected PointValidator(Encoder encoder) : base(encoder)
        {
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            Point p = (Point)(shape);
            if (queryRelation == QueryRelation.CONTAINS)
            {
                return TestWithinQuery(query, LatLonShape.CreateIndexableFields("dummy", p.GetLat(), p.GetLon())) == Component2D.WithinRelation.CANDIDATE;
            }

            return TestComponentQuery(query, LatLonShape.CreateIndexableFields("dummy", p.GetLat(), p.GetLon()));
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}
