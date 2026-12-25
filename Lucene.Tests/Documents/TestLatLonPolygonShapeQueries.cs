using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestLatLonPolygonShapeQueries : BaseLatLonShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Polygon;
    }

    protected override Field[] CreateIndexableFields(string field, object polygon)
    {
        return LatLonShape.CreateIndexableFields(field, (Polygon)polygon);
    }

    protected override Validator GetValidator()
    {
        return new PolygonValidator(this.encoder);
    }

    public class PolygonValidator : Validator
    {
        public PolygonValidator(Encoder encoder) : base(encoder)
        {
        }

        public override bool TestComponentQuery(IComponent2D query, object o)
        {
            Polygon polygon = (Polygon)o;
            if (queryRelation == QueryRelation.Contains)
            {
                return TestWithinQuery(query, LatLonShape.CreateIndexableFields("dummy", polygon)) == IComponent2D.WithinRelation.Candidate;
            }

            return TestComponentQuery(query, LatLonShape.CreateIndexableFields("dummy", polygon));
        }

        public virtual IComponent2D.WithinRelation TestWithinPolygon(IComponent2D query, Polygon polygon)
        {
            return TestWithinQuery(query, LatLonShape.CreateIndexableFields("dummy", polygon));
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(25000);
    }
}
