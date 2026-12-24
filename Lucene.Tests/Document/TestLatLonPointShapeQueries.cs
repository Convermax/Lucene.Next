using J2N;
using Lucene.Geo;
using Lucene.Tests.Geo;
using static Lucene.Document.ShapeField;

namespace Lucene.Document;

public class TestLatLonPointShapeQueries : BaseLatLonShapeTestCase
{
    protected override ShapeType GetShapeType()
    {
        return ShapeType.POINT;
    }

    protected override Line RandomQueryLine(params object[] shapes)
    {
        if (Random().NextInt(100) == 42)
        {
            // we want to ensure some cross, so randomly generate lines that share vertices with the
            // indexed point set
            int maxBound = (int)(Math.Floor(shapes.Length * 0.1D));
            if (maxBound < 2)
            {
                maxBound = shapes.Length;
            }

            double[] lats = new double[RandomNumbers.RandomIntBetween(Random(), 2, maxBound)];
            double[] lons = new double[lats.Length];
            for (int i = 0, j = 0; j < lats.Length && i < shapes.Length; ++i, ++j)
            {
                Point p = (Point)((shapes[i]));
                if (Random().NextBoolean() && p != null)
                {
                    lats[j] = p.GetLat();
                    lons[j] = p.GetLon();
                }
                else
                {
                    lats[j] = GeoTestUtil.NextLatitude();
                    lons[j] = GeoTestUtil.NextLongitude();
                }
            }

            return new Line(lats, lons);
        }

        return NextLine();
    }

    protected override Lucene.Document.Field[] CreateIndexableFields(string field, object point)
    {
        Point p = (Point)(point);
        return LatLonShape.CreateIndexableFields(field, p.GetLat(), p.GetLon());
    }

    protected override Validator GetValidator()
    {
        return new PointValidator(this.ENCODER);
    }

    internal class PointValidator : Validator
    {
        internal PointValidator(Encoder encoder) : base(encoder)
        {
        }

        public override bool TestComponentQuery(Component2D query, object shape)
        {
            Point p = (Point)(shape);
            if (queryRelation == QueryRelation.CONTAINS)
            {
                return TestWithinQuery(query, LatLonShape.CreateIndexableFields("dummy", p.GetLat(), p.GetLon())) == Component2D.WithinRelation.CANDIDATE;
            }

            return TestComponentQuery(query, LatLonShape.CreateIndexableFields("dummy", p.GetLat(), p.GetLon()));
        }
    }
}
