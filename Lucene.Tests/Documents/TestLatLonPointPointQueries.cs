using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestLatLonPointPointQueries : BaseLatLonPointTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Point;
    }

    protected override Validator GetValidator()
    {
        return new TestLatLonPointShapeQueries.PointValidator(this.encoder);
    }

    protected override Field[] CreateIndexableFields(string name, object o)
    {
        Point point = (Point)o;
        return new Field[]
        {
            new LatLonPoint(FieldName, point.Lat, point.Lon)
        };
    }

    protected class PointValidator : Validator
    {
        protected PointValidator(Encoder encoder) : base(encoder)
        {
        }

        public override bool TestComponentQuery(IComponent2D query, object shape)
        {
            Point p = (Point)shape;
            if (queryRelation == QueryRelation.Contains)
            {
                return TestWithinQuery(query, LatLonShape.CreateIndexableFields("dummy", p.Lat, p.Lon)) == IComponent2D.WithinRelation.Candidate;
            }

            return TestComponentQuery(query, LatLonShape.CreateIndexableFields("dummy", p.Lat, p.Lon));
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}
