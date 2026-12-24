using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestLatLonPointPointQueries : BaseLatLonPointTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override Validator GetValidator()
    {
        return new TestLatLonPointShapeQueries.PointValidator(this.ENCODER);
    }

    protected override Lucene.Documents.Field[] CreateIndexableFields(string name, object o)
    {
        Point point = (Point)(o);
        return new Lucene.Documents.Field[]
        {
            new LatLonPoint(FIELD_NAME, point.GetLat(), point.GetLon())
        };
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
