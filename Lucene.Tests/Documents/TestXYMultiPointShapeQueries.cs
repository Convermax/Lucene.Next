using Lucene.Geo;
using Lucene.Tests.Geo;
using static Lucene.Documents.ShapeField;

namespace Lucene.Documents;

public class TestXYMultiPointShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.Point;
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

    protected override Field[] CreateIndexableFields(string name, object o)
    {
        XYPoint[] points = (XYPoint[])o;
        IList<Field> allFields = new List<Field>();
        foreach (XYPoint point in points)
        {
            Field[] fields = XYShape.CreateIndexableFields(name, point.GetX(), point.GetY());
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
        internal TestXYPointShapeQueries.PointValidator Pointvalidator;
        internal MultiPointValidator(Encoder encoder) : base(encoder)
        {
            Pointvalidator = new TestXYPointShapeQueries.PointValidator(encoder);
        }

        public override Validator SetRelation(ShapeField.QueryRelation relation)
        {
            base.SetRelation(relation);
            Pointvalidator.queryRelation = relation;
            return this;
        }

        public override bool TestComponentQuery(IComponent2D query, object shape)
        {
            XYPoint[] points = (XYPoint[])shape;
            foreach (XYPoint p in points)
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
