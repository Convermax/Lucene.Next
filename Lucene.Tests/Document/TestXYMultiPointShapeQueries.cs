using J2N;
using Lucene.Geo;
using Lucene.Tests.Geo;
using static Lucene.Document.ShapeField;

namespace Lucene.Document;

public class TestXYMultiPointShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override XYPoint[] NextShape()
    {
        int n = Random().NextInt(4) + 1;
        XYPoint[] points = new XYPoint[n];
        for (int i = 0; i < n; i++)
        {
            points[i] = ShapeTestUtil.NextXYPoint();
        }

        return points;
    }

    protected override Lucene.Document.Field[] CreateIndexableFields(string name, object o)
    {
        XYPoint[] points = (XYPoint[])(o);
        IList<Lucene.Document.Field> allFields = new List<Lucene.Document.Field>();
        foreach (XYPoint point in points)
        {
            Lucene.Document.Field[] fields = XYShape.CreateIndexableFields(name, point.GetX(), point.GetY());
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
        internal TestXYPointShapeQueries.PointValidator POINTVALIDATOR;
        internal MultiPointValidator(Encoder encoder) : base(encoder)
        {
            POINTVALIDATOR = new TestXYPointShapeQueries.PointValidator(encoder);
        }

        public override Validator SetRelation(Lucene.Document.ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            POINTVALIDATOR.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            XYPoint[] points = (XYPoint[])(shape);
            foreach (XYPoint p in points)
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
