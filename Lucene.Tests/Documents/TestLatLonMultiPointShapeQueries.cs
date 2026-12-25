using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestLatLonMultiPointShapeQueries : BaseLatLonShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Point;
    }

    protected override Point[] NextShape()
    {
        int n = Random().NextInt(4) + 1;
        Point[] points = new Point[n];
        for (int i = 0; i < n; i++)
        {
            points[i] = (Point)ShapeType.Point.NextShape();
        }

        return points;
    }

    protected override Field[] CreateIndexableFields(string name, object o)
    {
        Point[] points = (Point[])o;
        IList<Field> allFields = new List<Field>();
        foreach (Point point in points)
        {
            Field[] fields = LatLonShape.CreateIndexableFields(name, point.GetLat(), point.GetLon());
            Collections.AddAll(allFields, fields);
        }

        return allFields.ToArray();
    }

    protected override Validator GetValidator()
    {
        return new MultiPointValidator(encoder);
    }

    protected class MultiPointValidator : Validator
    {
        internal TestLatLonPointShapeQueries.PointValidator Pointvalidator;
        internal MultiPointValidator(Encoder encoder) : base(encoder)
        {
            Pointvalidator = new TestLatLonPointShapeQueries.PointValidator(encoder);
        }

        public override Validator SetRelation(ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            Pointvalidator.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(IComponent2D query, object shape)
        {
            Point[] points = (Point[])shape;
            foreach (Point p in points)
            {
                bool b = Pointvalidator.TestComponentQuery(query, p);
                if (b == true && queryRelation == QueryRelation.Intersects)
                {
                    return true;
                }
                else if (b == true && queryRelation == QueryRelation.Contains)
                {
                    return true;
                }
                else if (b == false && queryRelation == QueryRelation.Disjoint)
                {
                    return false;
                }
                else if (b == false && queryRelation == QueryRelation.Within)
                {
                    return false;
                }
            }

            return queryRelation != QueryRelation.Intersects && queryRelation != QueryRelation.Contains;
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}
