using Lucene.Tests.Geo;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Geo;
public class TestGeoUtils : LuceneTestCase
{
    // We rely heavily on GeoUtils.circleToBBox so we test it here:
    public virtual void TestRandomCircleToBBox()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            double centerLat = GeoTestUtil.NextLatitude();
            double centerLon = GeoTestUtil.NextLongitude();
            double radiusMeters;
            if (Random().NextBoolean())
            {
                // Approx 4 degrees lon at the equator:
                radiusMeters = Random().NextDouble() * 444000;
            }
            else
            {
                radiusMeters = Random().NextDouble() * 50000000;
            }

            Rectangle bbox = Rectangle.FromPointDistance(centerLat, centerLon, radiusMeters);
            int numPointsToTry = 1000;
            for (int i = 0; i < numPointsToTry; i++)
            {
                double[] point = GeoTestUtil.NextPointNear(bbox);
                double lat = point[0];
                double lon = point[1];
                double distanceMeters = SloppyMath.HaversinMeters(centerLat, centerLon, lat, lon);
                // Haversin says it's within the circle:
                bool haversinSays = distanceMeters <= radiusMeters;
                // BBox says its within the box:
                bool bboxSays;
                if (bbox.CrossesDateline())
                {
                    if (lat >= bbox.minLat && lat <= bbox.maxLat)
                    {
                        bboxSays = lon <= bbox.maxLon || lon >= bbox.minLon;
                    }
                    else
                    {
                        bboxSays = false;
                    }
                }
                else
                {
                    bboxSays = lat >= bbox.minLat && lat <= bbox.maxLat && lon >= bbox.minLon && lon <= bbox.maxLon;
                }

                if (haversinSays)
                {
                    if (bboxSays == false)
                    {
                        DummySystem.@out.Println("centerLat=" + centerLat + " centerLon=" + centerLon + " radiusMeters=" + radiusMeters);
                        DummySystem.@out.Println("  bbox: lat=" + bbox.minLat + " to " + bbox.maxLat + " lon=" + bbox.minLon + " to " + bbox.maxLon);
                        DummySystem.@out.Println("  point: lat=" + lat + " lon=" + lon);
                        DummySystem.@out.Println("  haversin: " + distanceMeters);
                        Fail("point was within the distance according to haversin, but the bbox doesn't contain it");
                    }
                }
                else
                {
                }
            }
        }
    }

    // similar to testRandomCircleToBBox, but different, less evil, maybe simpler
    public virtual void TestBoundingBoxOpto()
    {
        int iters = AtLeast(100);
        for (int i = 0; i < iters; i++)
        {
            double lat = GeoTestUtil.NextLatitude();
            double lon = GeoTestUtil.NextLongitude();
            double radius = 50000000 * Random().NextDouble();
            Rectangle box = Rectangle.FromPointDistance(lat, lon, radius);
            Rectangle box1;
            Rectangle box2;
            if (box.CrossesDateline())
            {
                box1 = new Rectangle(box.minLat, box.maxLat, -180, box.maxLon);
                box2 = new Rectangle(box.minLat, box.maxLat, box.minLon, 180);
            }
            else
            {
                box1 = box;
                box2 = null;
            }

            for (int j = 0; j < 1000; j++)
            {
                double[] point = GeoTestUtil.NextPointNear(box);
                double lat2 = point[0];
                double lon2 = point[1];
                // if the point is within radius, then it should be in our bounding box
                if (SloppyMath.HaversinMeters(lat, lon, lat2, lon2) <= radius)
                {
                    AssertTrue(lat >= box.minLat && lat <= box.maxLat);
                    AssertTrue(lon >= box1.minLon && lon <= box1.maxLon || (box2 != null && lon >= box2.minLon && lon <= box2.maxLon));
                }
            }
        }
    }

    // test we can use haversinSortKey() for distance queries.
    public virtual void TestHaversinOpto()
    {
        int iters = AtLeast(100);
        for (int i = 0; i < iters; i++)
        {
            double lat = GeoTestUtil.NextLatitude();
            double lon = GeoTestUtil.NextLongitude();
            double radius = 50000000 * Random().NextDouble();
            Rectangle box = Rectangle.FromPointDistance(lat, lon, radius);
            if (box.maxLon - lon < 90 && lon - box.minLon < 90)
            {
                double minPartialDistance = Math.Max(SloppyMath.HaversinSortKey(lat, lon, lat, box.maxLon), SloppyMath.HaversinSortKey(lat, lon, box.maxLat, lon));
                for (int j = 0; j < 10000; j++)
                {
                    double[] point = GeoTestUtil.NextPointNear(box);
                    double lat2 = point[0];
                    double lon2 = point[1];
                    // if the point is within radius, then it should be <= our sort key
                    if (SloppyMath.HaversinMeters(lat, lon, lat2, lon2) <= radius)
                    {
                        AssertTrue(SloppyMath.HaversinSortKey(lat, lon, lat2, lon2) <= minPartialDistance);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Test infinite radius covers whole earth
    /// </summary>
    public virtual void TestInfiniteRect()
    {
        for (int i = 0; i < 1000; i++)
        {
            double centerLat = GeoTestUtil.NextLatitude();
            double centerLon = GeoTestUtil.NextLongitude();
            Rectangle rect = Rectangle.FromPointDistance(centerLat, centerLon, double.PositiveInfinity);
            AssertEquals(-180.0, rect.minLon, 0.0D);
            AssertEquals(180.0, rect.maxLon, 0.0D);
            AssertEquals(-90.0, rect.minLat, 0.0D);
            AssertEquals(90.0, rect.maxLat, 0.0D);
            AssertFalse(rect.CrossesDateline());
        }
    }

    public virtual void TestAxisLat()
    {
        double earthCircumference = 2D * Math.PI * GeoUtils.EARTH_MEAN_RADIUS_METERS;
        AssertEquals(90, Rectangle.AxisLat(0, earthCircumference / 4), 0.0D);
        for (int i = 0; i < 100; ++i)
        {
            bool reallyBig = Random().NextInt(10) == 0;
            double maxRadius = reallyBig ? 1.1 * earthCircumference : earthCircumference / 8;
            double radius = maxRadius * Random().NextDouble();
            double prevAxisLat = Rectangle.AxisLat(0.0D, radius);
            for (double lat = 0.1D; lat < 90D; lat += 0.1D)
            {
                double nextAxisLat = Rectangle.AxisLat(lat, radius);
                Rectangle bbox = Rectangle.FromPointDistance(lat, 180D, radius);
                double dist = SloppyMath.HaversinMeters(lat, 180D, nextAxisLat, bbox.maxLon);
                if (nextAxisLat < GeoUtils.MAX_LAT_INCL)
                {
                    AssertEquals("lat = " + lat, dist, radius, 0.1D);
                }

                AssertTrue("lat = " + lat, prevAxisLat <= nextAxisLat);
                prevAxisLat = nextAxisLat;
            }

            prevAxisLat = Rectangle.AxisLat(-0.0D, radius);
            for (double lat = -0.1D; lat > -90D; lat -= 0.1D)
            {
                double nextAxisLat = Rectangle.AxisLat(lat, radius);
                Rectangle bbox = Rectangle.FromPointDistance(lat, 180D, radius);
                double dist = SloppyMath.HaversinMeters(lat, 180D, nextAxisLat, bbox.maxLon);
                if (nextAxisLat > GeoUtils.MIN_LAT_INCL)
                {
                    AssertEquals("lat = " + lat, dist, radius, 0.1D);
                }

                AssertTrue("lat = " + lat, prevAxisLat >= nextAxisLat);
                prevAxisLat = nextAxisLat;
            }
        }
    }

    // TODO: does not really belong here, but we test it like this for now
    // we can make a fake IndexReader to send boxes directly to Point visitors instead?
    public virtual void TestCircleOpto()
    {
        Random random = Random();
        int iters = AtLeast(random, 3);
        for (int i = 0; i < iters; i++)
        {
            // circle
            double centerLat = -90 + 180.0 * random.NextDouble();
            double centerLon = -180 + 360.0 * random.NextDouble();
            double radius = 50000000D * random.NextDouble();
            Rectangle box = Rectangle.FromPointDistance(centerLat, centerLon, radius);
            // TODO: remove this leniency!
            if (box.CrossesDateline())
            {
                // try again...
                --i;
                continue;
            }

            double axisLat = Rectangle.AxisLat(centerLat, radius);
            int innerIters = AtLeast(100);
            for (int k = 0; k < innerIters; ++k)
            {
                double[] latBounds = new[]
                {
                    -90,
                    box.minLat,
                    axisLat,
                    box.maxLat,
                    90
                };
                double[] lonBounds = new[]
                {
                    -180,
                    box.minLon,
                    centerLon,
                    box.maxLon,
                    180
                };
                // first choose an upper left corner
                int maxLatRow = random.NextInt(4);
                double latMax = RandomInRange(random, latBounds[maxLatRow], latBounds[maxLatRow + 1]);
                int minLonCol = random.NextInt(4);
                double lonMin = RandomInRange(random, lonBounds[minLonCol], lonBounds[minLonCol + 1]);
                // now choose a lower right corner
                int minLatMaxRow = maxLatRow == 3 ? 3 : maxLatRow + 1; // make sure it will at least cross into the bbox
                int minLatRow = random.NextInt(minLatMaxRow);
                double latMin = RandomInRange(random, latBounds[minLatRow], Math.Min(latBounds[minLatRow + 1], latMax));
                // make sure it will at least cross into the bbox
                int maxLonMinCol = Math.Max(minLonCol, 1);
                int maxLonCol = maxLonMinCol + random.NextInt(4 - maxLonMinCol);
                double lonMax = RandomInRange(random, Math.Max(lonBounds[maxLonCol], lonMin), lonBounds[maxLonCol + 1]);
                if (Asserts.Enabled && !(latMax >= latMin))
                    throw new InvalidOperationException("latMax>=latMin");
                if (Asserts.Enabled && !(lonMax >= lonMin))
                    throw new InvalidOperationException("lonMax>=lonMin");
                if (IsDisjoint(centerLat, centerLon, radius, axisLat, latMin, latMax, lonMin, lonMax))
                {
                    // intersects says false: test a ton of points
                    for (int j = 0; j < 200; j++)
                    {
                        double lat = latMin + (latMax - latMin) * random.NextDouble();
                        double lon = lonMin + (lonMax - lonMin) * random.NextDouble();
                        if (random.NextBoolean())
                        {
                            // explicitly test an edge
                            int edge = random.NextInt(4);
                            if (edge == 0)
                            {
                                lat = latMin;
                            }
                            else if (edge == 1)
                            {
                                lat = latMax;
                            }
                            else if (edge == 2)
                            {
                                lon = lonMin;
                            }
                            else if (edge == 3)
                            {
                                lon = lonMax;
                            }
                        }

                        double distance = SloppyMath.HaversinMeters(centerLat, centerLon, lat, lon);
                        try
                        {
                            AssertTrue(String.Format(Locale.ROOT, "\nisDisjoint(\n" + "centerLat={0}\n" + "centerLon={1}\n" + "radius={2}\n" + "latMin={3}\n" + "latMax={4}\n" + "lonMin={5}\n" + "lonMax={6}) == false BUT\n" + "haversin({7}, {8}, {9}, {10}) = {11}\nbbox={12}", centerLat, centerLon, radius, latMin, latMax, lonMin, lonMax, centerLat, centerLon, lat, lon, distance, Rectangle.FromPointDistance(centerLat, centerLon, radius)), distance > radius);
                        }
                        catch (InvalidOperationException e)
                        {
                            EarthDebugger ed = new EarthDebugger();
                            ed.AddRect(latMin, latMax, lonMin, lonMax);
                            ed.AddCircle(centerLat, centerLon, radius, true);
                            DummySystem.@out.Println(ed.Finish());
                            throw;
                        }
                    }
                }
            }
        }
    }

    internal static double RandomInRange(Random random, double min, double max)
    {
        return min + (max - min) * random.NextDouble();
    }

    internal static bool IsDisjoint(double centerLat, double centerLon, double radius, double axisLat, double latMin, double latMax, double lonMin, double lonMax)
    {
        if ((centerLon < lonMin || centerLon > lonMax) && (axisLat + Rectangle.AXISLAT_ERROR < latMin || axisLat - Rectangle.AXISLAT_ERROR > latMax))
        {
            // circle not fully inside / crossing axis
            if (SloppyMath.HaversinMeters(centerLat, centerLon, latMin, lonMin) > radius && SloppyMath.HaversinMeters(centerLat, centerLon, latMin, lonMax) > radius && SloppyMath.HaversinMeters(centerLat, centerLon, latMax, lonMin) > radius && SloppyMath.HaversinMeters(centerLat, centerLon, latMax, lonMax) > radius)
            {
                // no points inside
                return true;
            }
        }

        return false;
    }

    public virtual void TestWithin90LonDegrees()
    {
        AssertTrue(GeoUtils.Within90LonDegrees(0, -80, 80));
        AssertFalse(GeoUtils.Within90LonDegrees(0, -100, 80));
        AssertFalse(GeoUtils.Within90LonDegrees(0, -80, 100));
        AssertTrue(GeoUtils.Within90LonDegrees(-150, 140, 170));
        AssertFalse(GeoUtils.Within90LonDegrees(-150, 120, 150));
        AssertTrue(GeoUtils.Within90LonDegrees(150, -170, -140));
        AssertFalse(GeoUtils.Within90LonDegrees(150, -150, -120));
    }
}