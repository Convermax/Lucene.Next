using J2N;
using Lucene.Geo;
using Lucene.Tests.Geo;
using static Lucene.Document.ShapeField;

namespace Lucene.Document;

public class TestXYPointShapeQueries : BaseXYShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override XYLine RandomQueryLine(params object[] shapes)
    {
        Random random = Random();
        if (random.NextInt(100) == 42)
        {
            // we want to ensure some cross, so randomly generate lines that share vertices with the
            // indexed point set
            int maxBound = (int)(Math.Floor(shapes.Length * 0.1D));
            if (maxBound < 2)
            {
                maxBound = shapes.Length;
            }

            float[] x = new float[RandomNumbers.RandomIntBetween(random, 2, maxBound)];
            float[] y = new float[x.Length];
            for (int i = 0, j = 0; j < x.Length && i < shapes.Length; ++i, ++j)
            {
                XYPoint p = (XYPoint)((shapes[i]));
                if (random.NextBoolean() && p != null)
                {
                    x[j] = p.GetX();
                    y[j] = p.GetY();
                }
                else
                {
                    x[j] = ShapeTestUtil.NextFloat(random);
                    y[j] = ShapeTestUtil.NextFloat(random);
                }
            }

            return new XYLine(x, y);
        }

        return NextLine();
    }

    protected override Lucene.Document.Field[] CreateIndexableFields(string field, object point)
    {
        XYPoint p = (XYPoint)(point);
        return XYShape.CreateIndexableFields(field, p.GetX(), p.GetY());
    }

    protected override Validator GetValidator()
    {
        return new PointValidator(this.ENCODER);
    }

    internal class PointValidator : Validator
    {
        public PointValidator(Encoder encoder) : base(encoder)
        {
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            XYPoint point = (XYPoint)(shape);
            if (queryRelation == QueryRelation.CONTAINS)
            {
                return TestWithinQuery(query, XYShape.CreateIndexableFields("dummy", point.GetX(), point.GetY())) == Component2D.WithinRelation.CANDIDATE;
            }

            return TestComponentQuery(query, XYShape.CreateIndexableFields("dummy", point.GetX(), point.GetY()));
        }
    }
}
