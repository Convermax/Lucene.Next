using Lucene.Index;
using Lucene.Tests.Geo;
using Lucene.Tests.Util;
using static Lucene.Index.PointValues;

namespace Lucene.Geo;

public class TestPoint2D : LuceneTestCase
{
    public virtual void TestTriangleDisjoint()
    {
        IComponent2D point2D = Point2D.Create(new Point(0, 0));
        double ax = 4;
        double ay = 4;
        double bx = 5;
        double by = 5;
        double cx = 5;
        double cy = 4;
        AssertFalse(point2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(point2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(point2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(point2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(IComponent2D.WithinRelation.DISJOINT, point2D.WithinTriangle(ax, ay, Random().NextBoolean(), bx, by, Random().NextBoolean(), cx, cy, Random().NextBoolean()));
    }

    public virtual void TestTriangleIntersects()
    {
        IComponent2D point2D = Point2D.Create(new Point(0, 0));
        double ax = 0.0;
        double ay = 0.0;
        double bx = 1;
        double by = 0;
        double cx = 0;
        double cy = 1;
        AssertTrue(point2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
        AssertTrue(point2D.IntersectsLine(ax, ay, bx, by));
        AssertFalse(point2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
        AssertFalse(point2D.ContainsLine(ax, ay, bx, by));
        AssertEquals(IComponent2D.WithinRelation.CANDIDATE, point2D.WithinTriangle(ax, ay, Random().NextBoolean(), bx, by, Random().NextBoolean(), cx, cy, Random().NextBoolean()));
    }

    public virtual void TestTriangleContains()
    {
        IComponent2D point2D = Point2D.Create(new Point(0, 0));
        double ax = 0.0;
        double ay = 0.0;
        AssertTrue(point2D.Contains(ax, ay));
        AssertEquals(IComponent2D.WithinRelation.CANDIDATE, point2D.WithinTriangle(ax, ay, Random().NextBoolean(), ax, ay, Random().NextBoolean(), ax, ay, Random().NextBoolean()));
    }

    public virtual void TestRandomTriangles()
    {
        IComponent2D point2D = Point2D.Create(new Point(GeoTestUtil.NextLatitude(), GeoTestUtil.NextLongitude()));
        for (int i = 0; i < 100; i++)
        {
            double ax = GeoTestUtil.NextLongitude();
            double ay = GeoTestUtil.NextLatitude();
            double bx = GeoTestUtil.NextLongitude();
            double by = GeoTestUtil.NextLatitude();
            double cx = GeoTestUtil.NextLongitude();
            double cy = GeoTestUtil.NextLatitude();
            double tMinX = StrictMath.Min(StrictMath.Min(ax, bx), cx);
            double tMaxX = StrictMath.Max(StrictMath.Max(ax, bx), cx);
            double tMinY = StrictMath.Min(StrictMath.Min(ay, by), cy);
            double tMaxY = StrictMath.Max(StrictMath.Max(ay, by), cy);
            PointValues.Relation r = point2D.Relate(tMinX, tMaxX, tMinY, tMaxY);
            if (r == Relation.CELL_OUTSIDE_QUERY)
            {
                AssertFalse(point2D.IntersectsTriangle(ax, ay, bx, by, cx, cy));
                AssertFalse(point2D.IntersectsLine(ax, ay, bx, by));
                AssertFalse(point2D.ContainsTriangle(ax, ay, bx, by, cx, cy));
                AssertFalse(point2D.ContainsLine(ax, ay, bx, by));
                AssertEquals(IComponent2D.WithinRelation.DISJOINT, point2D.WithinTriangle(ax, ay, Random().NextBoolean(), bx, by, Random().NextBoolean(), cx, cy, Random().NextBoolean()));
            }
        }
    }
}
