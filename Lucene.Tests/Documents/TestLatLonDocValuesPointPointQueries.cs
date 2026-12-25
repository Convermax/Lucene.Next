using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestLatLonDocValuesPointPointQueries : BaseLatLonDocValueTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Point;
    }

    protected override Field[] CreateIndexableFields(string name, object o)
    {
        Point point = (Point)o;
        Field[] fields = new Field[1];
        fields[0] = new LatLonDocValuesField(FieldName, point.Lat, point.Lon);
        return fields;
    }

    protected override Validator GetValidator()
    {
        return new TestLatLonPointShapeQueries.PointValidator(this.encoder);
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
