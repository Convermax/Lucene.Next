using static Org.Apache.Lucene.Tests.Geo.GeoTestUtil;
using static Org.Apache.Lucene.Index.PointValues;
using Org.Apache.Lucene.Tests.Geo;
using Org.Apache.Lucene.Tests.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Geo;
public class TestPolygon2D : LuceneTestCase
{
    /// <summary>
    /// Three boxes, an island inside a hole inside a shape
    /// </summary>
    public virtual void TestMultiPolygon()
    {
        Polygon hole = new Polygon(new double[] { -10, -10, 10, 10, -10 }, new double[] { -10, 10, 10, -10, -10 });
        Polygon outer = new Polygon(new double[] { -50, -50, 50, 50, -50 }, new double[] { -50, 50, 50, -50, -50 }, hole);
        Polygon island = new Polygon(new double[] { -5, -5, 5, 5, -5 }, new double[] { -5, 5, 5, -5, -5 });
        Component2D polygon = LatLonGeometry.Create(outer, island);
        // contains(point)
        // on the island
        AssertTrue(polygon.Contains(-2, 2));
        // in the hole
        AssertFalse(polygon.Contains(-6, 6));
        // on the mainland
        AssertTrue(polygon.Contains(-25, 25));
        // in the ocean
        AssertFalse(polygon.Contains(-51, 51));
        // relate(box): this can conservatively return CELL_CROSSES_QUERY
        // on the island
        AssertEquals(Relation.CELL_INSIDE_QUERY, polygon.Relate(-2, 2, -2, 2));
        // in the hole
        AssertEquals(Relation.CELL_OUTSIDE_QUERY, polygon.Relate(6, 7, 6, 7));
        // on the mainland
        AssertEquals(Relation.CELL_INSIDE_QUERY, polygon.Relate(24, 25, 24, 25));
        // in the ocean
        AssertEquals(Relation.CELL_OUTSIDE_QUERY, polygon.Relate(51, 52, 51, 52));
        AssertEquals(Relation.CELL_CROSSES_QUERY, polygon.Relate(-60, 60, -60, 60)); // enclosing us completely
        AssertEquals(Relation.CELL_CROSSES_QUERY, polygon.Relate(49, 51, 49, 51)); // overlapping the mainland
        // overlapping the hole
        AssertEquals(Relation.CELL_CROSSES_QUERY, polygon.Relate(9, 11, 9, 11));
        // overlapping the island
        AssertEquals(Relation.CELL_CROSSES_QUERY, polygon.Relate(5, 6, 5, 6));
    }

    public virtual void TestPacMan()
    {
        // pacman
        double[] px = new[]
        {
            0,
            10,
            10,
            0,
            -8,
            -10,
            -8,
            0,
            10,
            10,
            0
        };
        double[] py = new[]
        {
            0,
            5,
            9,
            10,
            9,
            0,
            -9,
            -10,
            -9,
            -5,
            0
        };
        // candidate crosses cell
        // -5;
        double xMin = 2;
        // 0.000001;
        double xMax = 11;
        // 0;
        double yMin = -1;
        // 5;
        double yMax = 1;
        // test cell crossing poly
        Component2D polygon = Polygon2D.Create(new Polygon(py, px));
        AssertEquals(Relation.CELL_CROSSES_QUERY, polygon.Relate(yMin, yMax, xMin, xMax));
    }

    public virtual void TestBoundingBox()
    {
        for (int i = 0; i < 100; i++)
        {
            Component2D polygon = Polygon2D.Create(NextPolygon());
            for (int j = 0; j < 100; j++)
            {
                double latitude = NextLatitude();
                double longitude = NextLongitude();
                // if the point is within poly, then it should be in our bounding box
                if (polygon.Contains(longitude, latitude))
                {
                    AssertTrue(latitude >= polygon.GetMinY() && latitude <= polygon.GetMaxY());
                    AssertTrue(longitude >= polygon.GetMinX() && longitude <= polygon.GetMaxX());
                }
            }
        }
    }

    // targets the bounding box directly
    public virtual void TestBoundingBoxEdgeCases()
    {
        for (int i = 0; i < 100; i++)
        {
            Polygon polygon = NextPolygon();
            Component2D impl = Polygon2D.Create(polygon);
            for (int j = 0; j < 100; j++)
            {
                double[] point = GeoTestUtil.NextPointNear(polygon);
                double latitude = point[0];
                double longitude = point[1];
                // if the point is within poly, then it should be in our bounding box
                if (impl.Contains(longitude, latitude))
                {
                    AssertTrue(latitude >= polygon.minLat && latitude <= polygon.maxLat);
                    AssertTrue(longitude >= polygon.minLon && longitude <= polygon.maxLon);
                }
            }
        }
    }

    /// <summary>
    /// If polygon.contains(box) returns true, then any point in that box should return true as well
    /// </summary>
    public virtual void TestContainsRandom()
    {
        int iters = AtLeast(50);
        for (int i = 0; i < iters; i++)
        {
            Polygon polygon = NextPolygon();
            Component2D impl = Polygon2D.Create(polygon);
            for (int j = 0; j < 100; j++)
            {
                Rectangle rectangle = GeoTestUtil.NextBoxNear(polygon);
                // allowed to conservatively return false
                if (impl.Relate(rectangle.minLat, rectangle.maxLat, rectangle.minLon, rectangle.maxLon) == Relation.CELL_INSIDE_QUERY)
                {
                    for (int k = 0; k < 500; k++)
                    {
                        // this tests in our range but sometimes outside! so we have to double-check its really
                        // in other box
                        double[] point = GeoTestUtil.NextPointNear(rectangle);
                        double latitude = point[0];
                        double longitude = point[1];
                        // check for sure its in our box
                        if (latitude >= rectangle.minLat && latitude <= rectangle.maxLat && longitude >= rectangle.minLon && longitude <= rectangle.maxLon)
                        {
                            AssertTrue(impl.Contains(latitude, longitude));
                        }
                    }

                    for (int k = 0; k < 100; k++)
                    {
                        // this tests in our range but sometimes outside! so we have to double-check its really
                        // in other box
                        double[] point = GeoTestUtil.NextPointNear(polygon);
                        double latitude = point[0];
                        double longitude = point[1];
                        // check for sure its in our box
                        if (latitude >= rectangle.minLat && latitude <= rectangle.maxLat && longitude >= rectangle.minLon && longitude <= rectangle.maxLon)
                        {
                            AssertTrue(impl.Contains(latitude, longitude));
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// If polygon.contains(box) returns true, then any point in that box should return true as well
    /// </summary>
     // different from testContainsRandom in that its not a purely random test. we iterate the vertices
    // of the polygon
    // and generate boxes near each one of those to try to be more efficient.
    public virtual void TestContainsEdgeCases()
    {
        for (int i = 0; i < 1000; i++)
        {
            Polygon polygon = NextPolygon();
            Component2D impl = Polygon2D.Create(polygon);
            for (int j = 0; j < 10; j++)
            {
                Rectangle rectangle = GeoTestUtil.NextBoxNear(polygon);
                // allowed to conservatively return false
                if (impl.Relate(rectangle.minLon, rectangle.maxLon, rectangle.minLat, rectangle.maxLat) == Relation.CELL_INSIDE_QUERY)
                {
                    for (int k = 0; k < 100; k++)
                    {
                        // this tests in our range but sometimes outside! so we have to double-check its really
                        // in other box
                        double[] point = GeoTestUtil.NextPointNear(rectangle);
                        double latitude = point[0];
                        double longitude = point[1];
                        // check for sure its in our box
                        if (latitude >= rectangle.minLat && latitude <= rectangle.maxLat && longitude >= rectangle.minLon && longitude <= rectangle.maxLon)
                        {
                            AssertTrue(impl.Contains(longitude, latitude));
                        }
                    }

                    for (int k = 0; k < 20; k++)
                    {
                        // this tests in our range but sometimes outside! so we have to double-check its really
                        // in other box
                        double[] point = GeoTestUtil.NextPointNear(polygon);
                        double latitude = point[0];
                        double longitude = point[1];
                        // check for sure its in our box
                        if (latitude >= rectangle.minLat && latitude <= rectangle.maxLat && longitude >= rectangle.minLon && longitude <= rectangle.maxLon)
                        {
                            AssertTrue(impl.Contains(longitude, latitude));
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// If polygon.intersects(box) returns false, then any point in that box should return false as
    /// well
    /// </summary>
    public virtual void TestIntersectRandom()
    {
        int iters = AtLeast(10);
        for (int i = 0; i < iters; i++)
        {
            Polygon polygon = NextPolygon();
            Component2D impl = Polygon2D.Create(polygon);
            int innerIters = AtLeast(10);
            for (int j = 0; j < innerIters; j++)
            {
                Rectangle rectangle = GeoTestUtil.NextBoxNear(polygon);
                // allowed to conservatively return true.
                if (impl.Relate(rectangle.minLon, rectangle.maxLon, rectangle.minLat, rectangle.maxLat) == Relation.CELL_OUTSIDE_QUERY)
                {
                    for (int k = 0; k < 1000; k++)
                    {
                        double[] point = GeoTestUtil.NextPointNear(rectangle);
                        // this tests in our range but sometimes outside! so we have to double-check its really
                        // in other box
                        double latitude = point[0];
                        double longitude = point[1];
                        // check for sure its in our box
                        if (latitude >= rectangle.minLat && latitude <= rectangle.maxLat && longitude >= rectangle.minLon && longitude <= rectangle.maxLon)
                        {
                            AssertFalse(impl.Contains(longitude, latitude));
                        }
                    }

                    for (int k = 0; k < 100; k++)
                    {
                        double[] point = GeoTestUtil.NextPointNear(polygon);
                        // this tests in our range but sometimes outside! so we have to double-check its really
                        // in other box
                        double latitude = point[0];
                        double longitude = point[1];
                        // check for sure its in our box
                        if (latitude >= rectangle.minLat && latitude <= rectangle.maxLat && longitude >= rectangle.minLon && longitude <= rectangle.maxLon)
                        {
                            AssertFalse(impl.Contains(longitude, latitude));
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// If polygon.intersects(box) returns false, then any point in that box should return false as
    /// well
    /// </summary>
     // different from testIntersectsRandom in that its not a purely random test. we iterate the
    // vertices of the polygon
    // and generate boxes near each one of those to try to be more efficient.
    public virtual void TestIntersectEdgeCases()
    {
        for (int i = 0; i < 100; i++)
        {
            Polygon polygon = NextPolygon();
            Component2D impl = Polygon2D.Create(polygon);
            for (int j = 0; j < 10; j++)
            {
                Rectangle rectangle = GeoTestUtil.NextBoxNear(polygon);
                // allowed to conservatively return false.
                if (impl.Relate(rectangle.minLon, rectangle.maxLon, rectangle.minLat, rectangle.maxLat) == Relation.CELL_OUTSIDE_QUERY)
                {
                    for (int k = 0; k < 100; k++)
                    {
                        // this tests in our range but sometimes outside! so we have to double-check its really
                        // in other box
                        double[] point = GeoTestUtil.NextPointNear(rectangle);
                        double latitude = point[0];
                        double longitude = point[1];
                        // check for sure its in our box
                        if (latitude >= rectangle.minLat && latitude <= rectangle.maxLat && longitude >= rectangle.minLon && longitude <= rectangle.maxLon)
                        {
                            AssertFalse(impl.Contains(longitude, latitude));
                        }
                    }

                    for (int k = 0; k < 50; k++)
                    {
                        // this tests in our range but sometimes outside! so we have to double-check its really
                        // in other box
                        double[] point = GeoTestUtil.NextPointNear(polygon);
                        double latitude = point[0];
                        double longitude = point[1];
                        // check for sure its in our box
                        if (latitude >= rectangle.minLat && latitude <= rectangle.maxLat && longitude >= rectangle.minLon && longitude <= rectangle.maxLon)
                        {
                            AssertFalse(impl.Contains(longitude, latitude));
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Tests edge case behavior with respect to insideness
    /// </summary>
    public virtual void TestEdgeInsideness()
    {
        Component2D poly = Polygon2D.Create(new Polygon(new double[] { -2, -2, 2, 2, -2 }, new double[] { -2, 2, 2, -2, -2 }));
        // bottom left corner: true
        AssertTrue(poly.Contains(-2, -2));
        // bottom right corner: true
        AssertTrue(poly.Contains(2, -2));
        // top left corner: true
        AssertTrue(poly.Contains(-2, 2));
        // top right corner: true
        AssertTrue(poly.Contains(2, 2));
        // bottom side: true
        AssertTrue(poly.Contains(-1, -2));
        // bottom side: true
        AssertTrue(poly.Contains(0, -2));
        // bottom side: true
        AssertTrue(poly.Contains(1, -2));
        // top side: true
        AssertTrue(poly.Contains(-1, 2));
        // top side: true
        AssertTrue(poly.Contains(0, 2));
        // top side: true
        AssertTrue(poly.Contains(1, 2));
        // right side: true
        AssertTrue(poly.Contains(2, -1));
        // right side: true
        AssertTrue(poly.Contains(2, 0));
        // right side: true
        AssertTrue(poly.Contains(2, 1));
        // left side: true
        AssertTrue(poly.Contains(-2, -1));
        // left side: true
        AssertTrue(poly.Contains(-2, 0));
        // left side: true
        AssertTrue(poly.Contains(-2, 1));
    }

    /// <summary>
    /// Tests edge case behavior with respect to insideness
    /// </summary>
    public virtual void TestIntersectsSameEdge()
    {
        Component2D poly = Polygon2D.Create(new Polygon(new double[] { -2, -2, 2, 2, -2 }, new double[] { -2, 2, 2, -2, -2 }));
        // line inside edge
        AssertTrue(poly.ContainsTriangle(-1, -1, 1, 1, -1, -1));
        AssertTrue(poly.ContainsTriangle(-2, -2, 2, 2, -2, -2));
        AssertTrue(poly.IntersectsTriangle(-1, -1, 1, 1, -1, -1));
        AssertTrue(poly.IntersectsTriangle(-2, -2, 2, 2, -2, -2));
        // line over edge
        AssertFalse(poly.ContainsTriangle(-4, -4, 4, 4, -4, -4));
        AssertFalse(poly.ContainsTriangle(-2, -2, 4, 4, 4, 4));
        AssertTrue(poly.IntersectsTriangle(-4, -4, 4, 4, -4, -4));
        AssertTrue(poly.IntersectsTriangle(-2, -2, 4, 4, 4, 4));
        // line inside edge
        AssertFalse(poly.ContainsTriangle(-1, -1, 3, 3, 1, 1));
        AssertFalse(poly.ContainsTriangle(-2, -2, 3, 3, 2, 2));
        AssertTrue(poly.IntersectsTriangle(-1, -1, 3, 3, 1, 1));
        AssertTrue(poly.IntersectsTriangle(-2, -2, 3, 3, 2, 2));
        // line over edge
        AssertFalse(poly.ContainsTriangle(-4, -4, 7, 7, 4, 4));
        AssertFalse(poly.ContainsTriangle(-2, -2, 7, 7, 4, 4));
        AssertTrue(poly.IntersectsTriangle(-4, -4, 7, 7, 4, 4));
        AssertTrue(poly.IntersectsTriangle(-2, -2, 7, 7, 4, 4));
    }

    /// <summary>
    /// Tests current impl against original algorithm
    /// </summary>
    public virtual void TestContainsAgainstOriginal()
    {
        int iters = AtLeast(100);
        for (int i = 0; i < iters; i++)
        {
            Polygon polygon = NextPolygon();
            // currently we don't generate these, but this test does not want holes.
            while (polygon.GetHoles().Length > 0)
            {
                polygon = NextPolygon();
            }

            Component2D impl = Polygon2D.Create(polygon);
            // random lat/lons against polygon
            for (int j = 0; j < 1000; j++)
            {
                double[] point = GeoTestUtil.NextPointNear(polygon);
                double latitude = point[0];
                double longitude = point[1];
                bool expected = GeoTestUtil.ContainsSlowly(polygon, longitude, latitude);
                AssertEquals(expected, impl.Contains(latitude, longitude));
            }
        }
    }

    // targets the polygon directly
    public virtual void TestRelateTriangle()
    {
        for (int i = 0; i < 100; ++i)
        {
            Polygon polygon = NextPolygon();
            Component2D impl = Polygon2D.Create(polygon);
            for (int j = 0; j < 100; j++)
            {
                double[] a = NextPointNear(polygon);
                double[] b = NextPointNear(polygon);
                double[] c = NextPointNear(polygon);
                // if the point is within poly, then triangle should not intersect
                if (impl.Contains(a[1], a[0]) || impl.Contains(b[1], b[0]) || impl.Contains(c[1], c[0]))
                {
                    AssertTrue(impl.IntersectsTriangle(a[1], a[0], b[1], b[0], c[1], c[0]));
                }
            }
        }
    }

    public virtual void TestRelateTriangleContainsPolygon()
    {
        Polygon polygon = new Polygon(new double[] { 0, 0, 1, 1, 0 }, new double[] { 0, 1, 1, 0, 0 });
        Component2D impl = Polygon2D.Create(polygon);
        AssertTrue(impl.IntersectsTriangle(-10, -1, 2, -1, 10, 10));
    }

    // test
    public virtual void TestRelateTriangleEdgeCases()
    {
        for (int i = 0; i < 100; ++i)
        {
            // random radius between 1Km and 100Km
            int randomRadius = RandomNumbers.RandomIntBetween(Random(), 1000, 100000);
            // random number of vertices
            int numVertices = RandomNumbers.RandomIntBetween(Random(), 100, 1000);
            Polygon polygon = CreateRegularPolygon(0, 0, randomRadius, numVertices);
            Component2D impl = Polygon2D.Create(polygon);
            // create and test a simple tessellation
            for (int j = 1; j < numVertices; ++j)
            {
                // center of poly
                double[] a = new double[]
                {
                    0D,
                    0D
                };
                double[] b = new double[]
                {
                    polygon.GetPolyLat(j - 1),
                    polygon.GetPolyLon(j - 1)
                };
                // occassionally test pancake triangles
                double[] c = Random().NextBoolean() ? new double[]
                {
                    polygon.GetPolyLat(j),
                    polygon.GetPolyLon(j)
                }

                : new double[]
                {
                    a[0],
                    a[1]
                };
                AssertTrue(impl.IntersectsTriangle(a[0], a[1], b[0], b[1], c[0], c[1]));
            }
        }
    }

    public virtual void TestLineCrossingPolygonPoints()
    {
        Polygon p = new Polygon(new double[] { 0, -1, 0, 1, 0 }, new double[] { -1, 0, 1, 0, -1 });
        Component2D polygon2D = Polygon2D.Create(p);
        bool intersects = polygon2D.IntersectsTriangle(GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(-1.5)), GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(0)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(1.5)), GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(0)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(-1.5)), GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(0)));
        AssertTrue(intersects);
    }

    public virtual void TestRandomLineCrossingPolygon()
    {
        Polygon p = GeoTestUtil.CreateRegularPolygon(0, 0, 1000, TestUtil.NextInt(Random(), 100, 10000));
        Component2D polygon2D = Polygon2D.Create(p);
        for (int i = 0; i < 1000; i++)
        {
            double longitude = GeoTestUtil.NextLongitude();
            double latitude = GeoTestUtil.NextLatitude();
            bool intersects = polygon2D.IntersectsTriangle(GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(-longitude)), GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(-latitude)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(longitude)), GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(latitude)), GeoEncodingUtils.DecodeLongitude(GeoEncodingUtils.EncodeLongitude(-longitude)), GeoEncodingUtils.DecodeLatitude(GeoEncodingUtils.EncodeLatitude(-latitude)));
            AssertTrue(intersects);
        }
    }
}