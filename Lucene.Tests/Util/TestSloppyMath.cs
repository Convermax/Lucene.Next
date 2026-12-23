using static Lucene.Util.SloppyMath;
using Lucene.Tests.Geo;
using Lucene.Tests.Util;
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

namespace Lucene.Util;
public class TestSloppyMath : LuceneTestCase
{
    // accuracy for cos()
    private static readonly double COS_DELTA = 1E-15;
    // accuracy for sin()
    private static readonly double SIN_DELTA = 1E-12;
    // accuracy for asin()
    private static readonly double ASIN_DELTA = 1E-7;
    // accuracy for haversinMeters()
    private static readonly double HAVERSIN_DELTA = 38E-2;
    // accuracy for haversinMeters() for "reasonable" distances (< 1000km)
    private static readonly double REASONABLE_HAVERSIN_DELTA = 1E-5;
    public virtual void TestCos()
    {
        AssertTrue(double.IsNaN(Cos(double.NaN)));
        AssertTrue(double.IsNaN(Cos(double.NegativeInfinity)));
        AssertTrue(double.IsNaN(Cos(double.PositiveInfinity)));
        AssertEquals(StrictMath.Cos(1), Cos(1), COS_DELTA);
        AssertEquals(StrictMath.Cos(0), Cos(0), COS_DELTA);
        AssertEquals(StrictMath.Cos(Math.PI / 2), Cos(Math.PI / 2), COS_DELTA);
        AssertEquals(StrictMath.Cos(-Math.PI / 2), Cos(-Math.PI / 2), COS_DELTA);
        AssertEquals(StrictMath.Cos(Math.PI / 4), Cos(Math.PI / 4), COS_DELTA);
        AssertEquals(StrictMath.Cos(-Math.PI / 4), Cos(-Math.PI / 4), COS_DELTA);
        AssertEquals(StrictMath.Cos(Math.PI * 2 / 3), Cos(Math.PI * 2 / 3), COS_DELTA);
        AssertEquals(StrictMath.Cos(-Math.PI * 2 / 3), Cos(-Math.PI * 2 / 3), COS_DELTA);
        AssertEquals(StrictMath.Cos(Math.PI / 6), Cos(Math.PI / 6), COS_DELTA);
        AssertEquals(StrictMath.Cos(-Math.PI / 6), Cos(-Math.PI / 6), COS_DELTA);
        // testing purely random longs is inefficient, as for stupid parameters we just
        // pass through to Math.cos() instead of doing some superduper arg reduction
        for (int i = 0; i < 10000; i++)
        {
            double d = Random().NextDouble() * SloppyMath.SIN_COS_MAX_VALUE_FOR_INT_MODULO;
            if (Random().NextBoolean())
            {
                d = -d;
            }

            AssertEquals(StrictMath.Cos(d), Cos(d), COS_DELTA);
        }
    }

    public virtual void TestSin()
    {
        AssertTrue(double.IsNaN(Sin(double.NaN)));
        AssertTrue(double.IsNaN(Sin(double.NegativeInfinity)));
        AssertTrue(double.IsNaN(Sin(double.PositiveInfinity)));
        AssertEquals(StrictMath.Sin(1), Sin(1), SIN_DELTA);
        AssertEquals(StrictMath.Sin(0), Sin(0), SIN_DELTA);
        AssertEquals(StrictMath.Sin(Math.PI / 2), Sin(Math.PI / 2), SIN_DELTA);
        AssertEquals(StrictMath.Sin(-Math.PI / 2), Sin(-Math.PI / 2), SIN_DELTA);
        AssertEquals(StrictMath.Sin(Math.PI / 4), Sin(Math.PI / 4), SIN_DELTA);
        AssertEquals(StrictMath.Sin(-Math.PI / 4), Sin(-Math.PI / 4), SIN_DELTA);
        AssertEquals(StrictMath.Sin(Math.PI * 2 / 3), Sin(Math.PI * 2 / 3), SIN_DELTA);
        AssertEquals(StrictMath.Sin(-Math.PI * 2 / 3), Sin(-Math.PI * 2 / 3), SIN_DELTA);
        AssertEquals(StrictMath.Sin(Math.PI / 6), Sin(Math.PI / 6), SIN_DELTA);
        AssertEquals(StrictMath.Sin(-Math.PI / 6), Sin(-Math.PI / 6), SIN_DELTA);
        // testing purely random longs is inefficient, as for stupid parameters we just
        // pass through to Math.sin() instead of doing some superduper arg reduction
        for (int i = 0; i < 10000; i++)
        {
            double d = Random().NextDouble() * SloppyMath.SIN_COS_MAX_VALUE_FOR_INT_MODULO;
            if (Random().NextBoolean())
            {
                d = -d;
            }

            AssertEquals(StrictMath.Sin(d), Sin(d), SIN_DELTA);
        }
    }

    public virtual void TestAsin()
    {
        AssertTrue(double.IsNaN(Asin(double.NaN)));
        AssertTrue(double.IsNaN(Asin(2)));
        AssertTrue(double.IsNaN(Asin(-2)));
        AssertEquals(-Math.PI / 2, Asin(-1), ASIN_DELTA);
        AssertEquals(-Math.PI / 3, Asin(-0.8660254), ASIN_DELTA);
        AssertEquals(-Math.PI / 4, Asin(-0.7071068), ASIN_DELTA);
        AssertEquals(-Math.PI / 6, Asin(-0.5), ASIN_DELTA);
        AssertEquals(0, Asin(0), ASIN_DELTA);
        AssertEquals(Math.PI / 6, Asin(0.5), ASIN_DELTA);
        AssertEquals(Math.PI / 4, Asin(0.7071068), ASIN_DELTA);
        AssertEquals(Math.PI / 3, Asin(0.8660254), ASIN_DELTA);
        AssertEquals(Math.PI / 2, Asin(1), ASIN_DELTA);
        // only values -1..1 are useful
        for (int i = 0; i < 10000; i++)
        {
            double d = Random().NextDouble();
            if (Random().NextBoolean())
            {
                d = -d;
            }

            AssertEquals(StrictMath.Asin(d), Asin(d), ASIN_DELTA);
            AssertTrue(Asin(d) >= -Math.PI / 2);
            AssertTrue(Asin(d) <= Math.PI / 2);
        }
    }

    public virtual void TestHaversin()
    {
        AssertTrue(double.IsNaN(HaversinMeters(1, 1, 1, double.NaN)));
        AssertTrue(double.IsNaN(HaversinMeters(1, 1, double.NaN, 1)));
        AssertTrue(double.IsNaN(HaversinMeters(1, double.NaN, 1, 1)));
        AssertTrue(double.IsNaN(HaversinMeters(double.NaN, 1, 1, 1)));
        AssertEquals(0, HaversinMeters(0, 0, 0, 0), 0D);
        AssertEquals(0, HaversinMeters(0, -180, 0, -180), 0D);
        AssertEquals(0, HaversinMeters(0, -180, 0, 180), 0D);
        AssertEquals(0, HaversinMeters(0, 180, 0, 180), 0D);
        AssertEquals(0, HaversinMeters(90, 0, 90, 0), 0D);
        AssertEquals(0, HaversinMeters(90, -180, 90, -180), 0D);
        AssertEquals(0, HaversinMeters(90, -180, 90, 180), 0D);
        AssertEquals(0, HaversinMeters(90, 180, 90, 180), 0D);
        // Test half a circle on the equator, using WGS84 mean earth radius in meters
        double earthRadiusMs = 6371008.7714;
        double halfCircle = earthRadiusMs * Math.PI;
        AssertEquals(halfCircle, HaversinMeters(0, 0, 0, 180), 0D);
        Random r = Random();
        double randomLat1 = 40.7143528 + (r.NextInt(10) - 5) * 360;
        double randomLon1 = -74.0059731 + (r.NextInt(10) - 5) * 360;
        double randomLat2 = 40.65 + (r.NextInt(10) - 5) * 360;
        double randomLon2 = -73.95 + (r.NextInt(10) - 5) * 360;
        ///AssertEquals(8572.1137, HaversinMeters(randomLat1, randomLon1, randomLat2, randomLon2), 0.01);
        // from solr and ES tests (with their respective epsilons)
        AssertEquals(0, HaversinMeters(40.7143528, -74.0059731, 40.7143528, -74.0059731), 0D);
        AssertEquals(5285.89, HaversinMeters(40.7143528, -74.0059731, 40.759011, -73.9844722), 0.01D);
        AssertEquals(462.10, HaversinMeters(40.7143528, -74.0059731, 40.718266, -74.007819), 0.01D);
        AssertEquals(1054.98, HaversinMeters(40.7143528, -74.0059731, 40.7051157, -74.0088305), 0.01D);
        AssertEquals(1258.12, HaversinMeters(40.7143528, -74.0059731, 40.7247222, -74), 0.01D);
        AssertEquals(2028.52, HaversinMeters(40.7143528, -74.0059731, 40.731033, -73.9962255), 0.01D);
        AssertEquals(8572.11, HaversinMeters(40.7143528, -74.0059731, 40.65, -73.95), 0.01D);
    }

    /// <summary>
    /// Test this method sorts the same way as real haversin
    /// </summary>
    public virtual void TestHaversinSortKey()
    {
        int iters = AtLeast(10000);
        for (int i = 0; i < iters; i++)
        {
            double centerLat = GeoTestUtil.NextLatitude();
            double centerLon = GeoTestUtil.NextLongitude();
            double lat1 = GeoTestUtil.NextLatitude();
            double lon1 = GeoTestUtil.NextLongitude();
            double lat2 = GeoTestUtil.NextLatitude();
            double lon2 = GeoTestUtil.NextLongitude();
            int expected = Integer.Signum(DoubleUtils.Compare(HaversinMeters(centerLat, centerLon, lat1, lon1), HaversinMeters(centerLat, centerLon, lat2, lon2)));
            int actual = Integer.Signum(DoubleUtils.Compare(HaversinSortKey(centerLat, centerLon, lat1, lon1), HaversinSortKey(centerLat, centerLon, lat2, lon2)));
            AssertEquals(expected, actual);
            AssertEquals(HaversinMeters(centerLat, centerLon, lat1, lon1), HaversinMeters(HaversinSortKey(centerLat, centerLon, lat1, lon1)), 0.0D);
            AssertEquals(HaversinMeters(centerLat, centerLon, lat2, lon2), HaversinMeters(HaversinSortKey(centerLat, centerLon, lat2, lon2)), 0.0D);
        }
    }

    public virtual void TestHaversinFromSortKey()
    {
        AssertEquals(0.0, HaversinMeters(0), 0.0D);
    }

    public virtual void TestAgainstSlowVersion()
    {
        for (int i = 0; i < 100000; i++)
        {
            double lat1 = GeoTestUtil.NextLatitude();
            double lon1 = GeoTestUtil.NextLongitude();
            double lat2 = GeoTestUtil.NextLatitude();
            double lon2 = GeoTestUtil.NextLongitude();
            double expected = SlowHaversin(lat1, lon1, lat2, lon2);
            double actual = HaversinMeters(lat1, lon1, lat2, lon2);
            AssertEquals(expected, actual, HAVERSIN_DELTA);
        }
    }

    /// <summary>
    /// Step across the whole world to find huge absolute errors. Don't rely on random number generator
    /// to pick these massive distances.
    /// </summary>
    public virtual void TestAcrossWholeWorldSteps()
    {
        for (int lat1 = -90; lat1 <= 90; lat1 += 10)
        {
            for (int lon1 = -180; lon1 <= 180; lon1 += 10)
            {
                for (int lat2 = -90; lat2 <= 90; lat2 += 10)
                {
                    for (int lon2 = -180; lon2 <= 180; lon2 += 10)
                    {
                        double expected = SlowHaversin(lat1, lon1, lat2, lon2);
                        double actual = HaversinMeters(lat1, lon1, lat2, lon2);
                        AssertEquals(expected, actual, HAVERSIN_DELTA);
                    }
                }
            }
        }
    }

    public virtual void TestAgainstSlowVersionReasonable()
    {
        for (int i = 0; i < 100000; i++)
        {
            double lat1 = GeoTestUtil.NextLatitude();
            double lon1 = GeoTestUtil.NextLongitude();
            double lat2 = GeoTestUtil.NextLatitude();
            double lon2 = GeoTestUtil.NextLongitude();
            double expected = HaversinMeters(lat1, lon1, lat2, lon2);
            if (expected < 1000000)
            {
                double actual = SlowHaversin(lat1, lon1, lat2, lon2);
                AssertEquals(expected, actual, REASONABLE_HAVERSIN_DELTA);
            }
        }
    }

    // simple incorporation of the wikipedia formula
    private static double SlowHaversin(double lat1, double lon1, double lat2, double lon2)
    {
        double h1 = (1d - StrictMath.Cos(StrictMath.ToRadians(lat2) - StrictMath.ToRadians(lat1))) / 2d;
        double h2 = (1d - StrictMath.Cos(StrictMath.ToRadians(lon2) - StrictMath.ToRadians(lon1))) / 2d;
        double h = h1 + StrictMath.Cos(StrictMath.ToRadians(lat1)) * StrictMath.Cos(StrictMath.ToRadians(lat2)) * h2;
        return 2d * 6371008.7714 * StrictMath.Asin(Math.Min(1, Math.Sqrt(h)));
    }
}