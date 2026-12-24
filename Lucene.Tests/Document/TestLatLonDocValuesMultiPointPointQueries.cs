using J2N;
using Lucene.Geo;
using static Lucene.Document.ShapeField;

namespace Lucene.Document;

public class TestLatLonDocValuesMultiPointPointQueries : BaseLatLonDocValueTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override object NextShape()
    {
        int n = Random().NextInt(4) + 1;
        Point[] points = new Point[n];
        for (int i = 0; i < n; i++)
        {
            points[i] = (Point)(ShapeType.POINT.NextShape());
        }

        return points;
    }

    protected override Lucene.Document.Field[] CreateIndexableFields(string name, object o)
    {
        Point[] points = (Point[])(o);
        Lucene.Document.Field[] fields = new Lucene.Document.Field[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            fields[i] = new LatLonDocValuesField(FIELD_NAME, points[i].GetLat(), points[i].GetLon());
        }

        return fields;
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

        public override Validator SetRelation(Lucene.Document.ShapeField.QueryRelation relation)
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
