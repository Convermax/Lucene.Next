using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestXYPolygonShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POLYGON;
    }

    protected override Lucene.Documents.Field[] CreateIndexableFields(string field, object polygon)
    {
        return XYShape.CreateIndexableFields(field, (XYPolygon)(polygon));
    }

    protected override Validator GetValidator()
    {
        return new PolygonValidator(this.ENCODER);
    }

    internal class PolygonValidator : Validator
    {
        public PolygonValidator(Encoder encoder) : base(encoder)
        {
        }

        public override bool TestComponentQuery(Component2D query, object o)
        {
            XYPolygon polygon = (XYPolygon)(o);
            if (queryRelation == QueryRelation.CONTAINS)
            {
                return TestWithinQuery(query, XYShape.CreateIndexableFields("dummy", polygon)) == Component2D.WithinRelation.CANDIDATE;
            }

            return TestComponentQuery(query, XYShape.CreateIndexableFields("dummy", polygon));
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(25000);
    }
}
