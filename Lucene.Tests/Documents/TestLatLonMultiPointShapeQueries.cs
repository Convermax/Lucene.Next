using Lucene.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestLatLonMultiPointShapeQueries : BaseLatLonShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override Point[] NextShape()
    {
        int n = Random().NextInt(4) + 1;
        Point[] points = new Point[n];
        for (int i = 0; i < n; i++)
        {
            points[i] = (Point)(ShapeType.POINT.NextShape());
        }

        return points;
    }

    protected override Lucene.Documents.Field[] CreateIndexableFields(string name, object o)
    {
        Point[] points = (Point[])(o);
        IList<Lucene.Documents.Field> allFields = new List<Lucene.Documents.Field>();
        foreach (Point point in points)
        {
            Lucene.Documents.Field[] fields = LatLonShape.CreateIndexableFields(name, point.GetLat(), point.GetLon());
            Collections.AddAll(allFields, fields);
        }

        return allFields.ToArray();
    }

    protected override Validator GetValidator()
    {
        return new MultiPointValidator(ENCODER);
    }

    protected class MultiPointValidator : Validator
    {
        internal TestLatLonPointShapeQueries.PointValidator POINTVALIDATOR;
        internal MultiPointValidator(Encoder encoder) : base(encoder)
        {
            POINTVALIDATOR = new TestLatLonPointShapeQueries.PointValidator(encoder);
        }

        public override Validator SetRelation(Lucene.Documents.ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            POINTVALIDATOR.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            Point[] points = (Point[])(shape);
            foreach (Point p in points)
            {
                bool b = POINTVALIDATOR.TestComponentQuery(query, p);
                if (b == true && queryRelation == QueryRelation.INTERSECTS)
                {
                    return true;
                }
                else if (b == true && queryRelation == QueryRelation.CONTAINS)
                {
                    return true;
                }
                else if (b == false && queryRelation == QueryRelation.DISJOINT)
                {
                    return false;
                }
                else if (b == false && queryRelation == QueryRelation.WITHIN)
                {
                    return false;
                }
            }

            return queryRelation != QueryRelation.INTERSECTS && queryRelation != QueryRelation.CONTAINS;
        }
    }

    [Nightly]
    public override void TestRandomBig()
    {
        DoTestRandom(10000);
    }
}
