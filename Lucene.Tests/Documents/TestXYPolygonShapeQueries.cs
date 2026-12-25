using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestXYPolygonShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Polygon;
    }

    protected override Field[] CreateIndexableFields(string field, object polygon)
    {
        return XYShape.CreateIndexableFields(field, (XYPolygon)polygon);
    }

    protected override Validator GetValidator()
    {
        return new PolygonValidator(this.encoder);
    }

    internal class PolygonValidator : Validator
    {
        public PolygonValidator(Encoder encoder) : base(encoder)
        {
        }

        public override bool TestComponentQuery(IComponent2D query, object o)
        {
            XYPolygon polygon = (XYPolygon)o;
            if (queryRelation == QueryRelation.Contains)
            {
                return TestWithinQuery(query, XYShape.CreateIndexableFields("dummy", polygon)) == IComponent2D.WithinRelation.Candidate;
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
